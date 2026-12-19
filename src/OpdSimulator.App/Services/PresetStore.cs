namespace OpdSimulator.App.Services;

using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog;

/// <summary>
/// Thrown for deterministic, user-facing preset failures: schema mismatch,
/// missing file, invalid external JSON, collisions without an overwrite, or
/// an underlying file-system error.
/// </summary>
public sealed class PresetException : Exception
{
    /// <summary>Creates the exception with a clean message.</summary>
    public PresetException(string message) : base(message)
    {
    }
}

/// <summary>
/// Cross-platform persistence of <see cref="Preset"/> files under
/// <c>&lt;ApplicationData&gt;/OpdSimulator/presets</c> (AGENTS §17.2) —
/// Linux resolves to <c>~/.config/OpdSimulator/presets</c>, Windows to
/// <c>%APPDATA%\OpdSimulator\presets</c>. All naming is sanitised and
/// compared case-insensitively so behaviour is consistent on both platforms.
/// </summary>
public sealed class PresetStore
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private readonly string _directory;

    /// <summary>Creates a store rooted at the platform's ApplicationData preset directory.</summary>
    public PresetStore()
        : this(DefaultDirectory)
    {
    }

    /// <summary>Creates a store rooted at an explicit directory (used by tests).</summary>
    /// <param name="directory">The preset root directory; created on demand.</param>
    public PresetStore(string directory)
    {
        _directory = directory ?? throw new ArgumentNullException(nameof(directory));
    }

    /// <summary>The default per-user preset directory (never the working directory).</summary>
    public static string DefaultDirectory
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "OpdSimulator",
            "presets");

    /// <summary>Gets the directory this store writes into.</summary>
    public string DirectoryPath => _directory;

    /// <summary>
    /// Seeds the built-in presets into this store once. A marker file records
    /// that the pass ran, so presets the user deliberately deletes are not
    /// re-created on the next launch. Existing files are never overwritten.
    /// File-system failures are logged and leave the panel usable with an
    /// empty preset list.
    /// </summary>
    public void EnsureDefaultPresets()
    {
        try
        {
            Directory.CreateDirectory(_directory);
            string marker = Path.Combine(_directory, BuiltInPresets.MarkerFileName);
            if (File.Exists(marker))
            {
                return;
            }

            foreach (var preset in BuiltInPresets.Create())
            {
                if (preset.Name is null || FindExistingFile(preset.Name) is not null)
                {
                    continue;
                }

                Save(preset);
            }

            File.WriteAllText(marker, DateTimeOffset.UtcNow.ToString("O"), Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException
                                   or UnauthorizedAccessException
                                   or SecurityException
                                   or NotSupportedException
                                   or PresetException)
        {
            Log.Warning(ex, "Default presets could not be seeded in {Directory}", _directory);
        }
    }

    /// <summary>
    /// Writes or overwrites a preset (collisions overwrite by design). A name
    /// that matches an existing file case-insensitively overwrites that file
    /// under its existing casing, so Linux never accumulates two presets whose
    /// names differ only in case.
    /// </summary>
    /// <param name="preset">The preset to persist; its <see cref="Preset.Name"/>
    /// selects the file.</param>
    /// <exception cref="PresetException">If <see cref="Preset.SchemaVersion"/>
    /// is not the current version, the name is empty after sanitisation, or the
    /// file cannot be written.</exception>
    public void Save(Preset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        Guard("The preset could not be saved", () =>
        {
            string requested = ValidateName(preset.Name);
            if (preset.SchemaVersion != Preset.CurrentSchemaVersion)
            {
                throw new PresetException(
                    $"Preset schema {preset.SchemaVersion} is not supported; expected schema {Preset.CurrentSchemaVersion}.");
            }

            Directory.CreateDirectory(_directory);
            string? existing = FindExistingFile(requested);
            string path = existing ?? PathFor(requested);
            string canonicalName = existing is not null
                ? Path.GetFileNameWithoutExtension(existing)
                : requested;

            preset.Name = canonicalName;
            preset.ModifiedUtc = DateTimeOffset.UtcNow.ToString("O");
            if (string.IsNullOrEmpty(preset.CreatedUtc))
            {
                preset.CreatedUtc = preset.ModifiedUtc;
            }

            File.WriteAllText(path, JsonSerializer.Serialize(preset, JsonOptions), Encoding.UTF8);
        });
    }

    /// <summary>Loads a preset by name (case-insensitive on every platform).</summary>
    /// <returns>The parsed, schema-checked preset.</returns>
    /// <exception cref="PresetException">If it does not exist, the schema
    /// version is unsupported, or the file cannot be read.</exception>
    public Preset Load(string name) => Guard("The preset could not be loaded", () =>
    {
        string requested = ValidateName(name);
        string path = ResolveFile(requested);
        if (!File.Exists(path))
        {
            throw new PresetException($"Preset '{name}' was not found.");
        }

        string fallbackName = Path.GetFileNameWithoutExtension(path);
        return Parse(File.ReadAllText(path, Encoding.UTF8), fallbackName);
    });

    /// <summary>
    /// Lists preset display names, sorted case-insensitively. A legacy
    /// <c>_lastSession.json</c> from an older build is never listed or
    /// auto-restored (FR-UI-21).
    /// </summary>
    /// <exception cref="PresetException">If the preset directory cannot be read.</exception>
    public IReadOnlyList<string> List() => Guard("The preset list could not be read", () =>
    {
        if (!Directory.Exists(_directory))
        {
            return Array.Empty<string>();
        }

        return Directory.GetFiles(_directory, "*.json")
            .Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Where(n => !string.IsNullOrEmpty(n)
                        && !string.Equals(n, "_lastSession", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    });

    /// <summary>Deletes a preset (no-op when it does not exist).</summary>
    /// <exception cref="PresetException">If the name is invalid or the file cannot be deleted.</exception>
    public void Delete(string name) => Guard("The preset could not be deleted", () =>
    {
        string path = ResolveFile(ValidateName(name));
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    });

    /// <summary>
    /// Renames a preset on disk and updates the stored <c>name</c> field so a
    /// subsequent load and dropdown selection use the new name.
    /// </summary>
    /// <exception cref="PresetException">If the source does not exist, the
    /// destination already exists (case-insensitively), or the file cannot be
    /// updated.</exception>
    public void Rename(string currentName, string newName) => Guard("The preset could not be renamed", () =>
    {
        string fromRequested = ValidateName(currentName);
        string toName = ValidateName(newName);
        string from = ResolveFile(fromRequested);

        if (!File.Exists(from))
        {
            throw new PresetException($"Preset '{currentName}' was not found.");
        }

        if (string.Equals(
            Path.GetFileNameWithoutExtension(from),
            toName,
            StringComparison.OrdinalIgnoreCase))
        {
            return; // renaming to itself (including a case-only rename) is a no-op
        }

        string? existingDestination = FindExistingFile(toName);
        if (existingDestination is not null
            && !string.Equals(existingDestination, from, StringComparison.Ordinal))
        {
            throw new PresetException($"A preset named '{newName}' already exists.");
        }

        string fromDisplayName = Path.GetFileNameWithoutExtension(from);
        var preset = Parse(File.ReadAllText(from, Encoding.UTF8), fromDisplayName);
        preset.Name = toName;

        // Write the destination before deleting the source so a failed write
        // leaves the original file intact.
        File.WriteAllText(PathFor(toName), JsonSerializer.Serialize(preset, JsonOptions), Encoding.UTF8);
        File.Delete(from);
    });

    /// <summary>Duplicates a preset under a new name.</summary>
    /// <exception cref="PresetException">If the source is missing, the copy
    /// name collides case-insensitively, or the file cannot be read/written.</exception>
    public void Duplicate(string sourceName, string copyName) => Guard("The preset could not be duplicated", () =>
    {
        string source = ValidateName(sourceName);
        string copy = ValidateName(copyName);
        if (FindExistingFile(copy) is not null)
        {
            throw new PresetException($"A preset named '{copyName}' already exists.");
        }

        var preset = Load(source);
        preset.Name = copy;
        preset.CreatedUtc = DateTimeOffset.UtcNow.ToString("O");
        Save(preset);
    });

    /// <summary>Registers an external JSON preset file, validating it first.</summary>
    /// <returns>The imported preset's name.</returns>
    /// <exception cref="PresetException">If the file is unreadable, schema-mismatched, or its name collides.</exception>
    public string Import(string sourcePath) => Guard("The preset could not be imported", () =>
    {
        if (!File.Exists(sourcePath))
        {
            throw new PresetException($"The preset file '{sourcePath}' was not found.");
        }

        string json = File.ReadAllText(sourcePath, Encoding.UTF8);
        var preset = Parse(json, null);
        string name = ValidateName(preset.Name);
        if (FindExistingFile(name) is not null)
        {
            throw new PresetException($"A preset named '{name}' already exists. Duplicate or overwrite it first.");
        }

        preset.Name = name;
        Save(preset);
        return preset.Name;
    });

    /// <summary>Copies a stored preset out to an arbitrary path.</summary>
    /// <exception cref="PresetException">If the preset does not exist or the file cannot be copied.</exception>
    public void Export(string name, string targetPath) => Guard("The preset could not be exported", () =>
    {
        string from = ResolveFile(ValidateName(name));
        if (!File.Exists(from))
        {
            throw new PresetException($"Preset '{name}' was not found.");
        }

        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.Copy(from, targetPath, overwrite: true);
    });

    /// <summary>Reports whether a preset name exists (case-insensitive).</summary>
    public bool Exists(string name)
    {
        try
        {
            return Guard("The preset list could not be read", () => FindExistingFile(ValidateName(name)) is not null);
        }
        catch (PresetException)
        {
            return false;
        }
    }

    private Preset Parse(string json, string? expectedName)
    {
        Preset? preset;
        try
        {
            preset = JsonSerializer.Deserialize<Preset>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new PresetException($"The preset file is not valid JSON: {ex.Message}");
        }

        if (preset is null)
        {
            throw new PresetException("The preset file contains no preset document.");
        }
        if (preset.SchemaVersion != Preset.CurrentSchemaVersion)
        {
            throw new PresetException(
                $"Preset schema {preset.SchemaVersion} is not supported; expected schema {Preset.CurrentSchemaVersion}.");
        }
        if (string.IsNullOrWhiteSpace(preset.Name))
        {
            if (expectedName is not null)
            {
                preset.Name = expectedName;
            }
            else
            {
                throw new PresetException("The preset has no name.");
            }
        }

        return preset;
    }

    private string PathFor(string name) => Path.Combine(_directory, name + ".json");

    private string? FindExistingFile(string name)
    {
        if (!Directory.Exists(_directory))
        {
            return null;
        }

        // Resolve against the directory listing rather than probing PathFor(name):
        // on a case-insensitive file system File.Exists succeeds for "casey.json"
        // while the file on disk is "Casey.json", losing the stored casing. The
        // listing reports the real entry name on every platform.
        string? caseInsensitiveMatch = null;
        foreach (string file in Directory.GetFiles(_directory, "*.json"))
        {
            string stem = Path.GetFileNameWithoutExtension(file);
            if (string.Equals(stem, name, StringComparison.Ordinal))
            {
                return file;
            }

            if (caseInsensitiveMatch is null
                && string.Equals(stem, name, StringComparison.OrdinalIgnoreCase))
            {
                caseInsensitiveMatch = file;
            }
        }

        return caseInsensitiveMatch;
    }

    private string ResolveFile(string name) => FindExistingFile(name) ?? PathFor(name);

    private static void Guard(string failureMessage, Action body)
        => Guard<object?>(failureMessage, () =>
        {
            body();
            return null;
        });

    private static T Guard<T>(string failureMessage, Func<T> body)
    {
        try
        {
            return body();
        }
        catch (PresetException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException
                                   or UnauthorizedAccessException
                                   or SecurityException
                                   or NotSupportedException)
        {
            Log.Error(ex, "Preset operation failed: {FailureMessage}", failureMessage);
            throw new PresetException($"{failureMessage}: {ex.Message}");
        }
    }

    private static string ValidateName(string? name)
    {
        string sanitised = PresetNaming.Sanitize(name);
        if (sanitised.Length == 0)
        {
            throw new PresetException("The preset name is empty or contains only characters that are not allowed on disk.");
        }
        return sanitised;
    }

    private static JsonSerializerOptions CreateJsonOptions()
        => new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() },
        };
}

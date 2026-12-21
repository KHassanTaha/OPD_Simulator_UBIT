using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpdSimulator.App;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// The welcome card is the first thing the grader sees. It must name the course
/// as "Modelling and Simulation" beside its code and list every group member
/// with the roll number the university records.
/// </summary>
public sealed class CourseIdentityTests
{
    [Fact]
    public void CourseIdentity_NamesTheCourseAndItsCode()
    {
        Assert.Equal("CS-577", CourseInfo.CourseCode);
        Assert.Equal("Modelling and Simulation", CourseInfo.CourseName);
    }

    [Fact]
    public void WelcomeMembers_ShowEachNameWithItsRollNumber()
    {
        var vm = new WelcomeCardViewModel();

        Assert.Equal(
            new[]
            {
                "Taha Hassan Khan — EB-24210006122",
                "Anas Shoaib — EB-24210006013",
                "Hamza Wahaj — EB-24210006025",
                "M. Shayan Ghouri — EB-24210006073",
                "Syed Zayan Ali — EB-24210006119",
                "Yahya Arif Butt — EB-24210006130",
            },
            vm.Members);

        Assert.Equal(CourseInfo.Members.Length, CourseInfo.RollNumbers.Length);
        Assert.All(CourseInfo.RollNumbers, roll =>
        {
            Assert.Matches("^EB-[0-9]{11}$", roll);
        });
    }

    [AvaloniaFact]
    public void WelcomeCard_RendersTheCourseLineAndEveryMember()
    {
        var card = new WelcomeCard { DataContext = new WelcomeCardViewModel() };
        var host = new Window { Content = card, Width = 640, Height = 720 };
        host.Show();
        try
        {
            host.UpdateLayout();
            var texts = host.GetVisualDescendants().OfType<TextBlock>()
                .Select(t => t.Text)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToArray();

            Assert.Contains("CS-577 — Modelling and Simulation", texts);
            foreach (string member in new WelcomeCardViewModel().Members)
            {
                Assert.Contains(member, texts);
            }
        }
        finally
        {
            host.Close();
        }
    }
}

# OPD Clinic Queue Simulator

This guide explains how to set up a clinic, follow patients through the queue and read a report. Press F1 to open Help and Escape to return to your previous tab.

- Choose Quick start for a worked example.
- Choose Loading real data to use your own patient file.
- Choose Reading the results to understand the charts and tables.

## Quick start

Try a small clinic without uploading a file.

1. Open Simulation. In Data, choose Enter parameters manually.
2. In Model, use rates per minute and exponential arrivals. Enter 0.5 for the arrival rate.
3. Choose three stages. Use the settings below. Choose FIFO and exponential service.
4. Set the probability of leaving after Screening to 0.4.
5. In Run, select Use a fixed seed and enter 42 to repeat this example.
6. Click Start Calculation. Look at the patient counts and average wait first.

| Stage | Servers | Rate per server per minute |
|---|---|---|
| Reception | 1 | 0.8 |
| Screening | 2 | 0.6 |
| Doctor | 3 | 0.4 |

## The main screen

- Simulation sets up the clinic and shows results. Use the numbered steps to go back and change a setting.
- Input previews your file and checks how well distributions fit the data.
- Theory solves one queue independently of the simulation.
- Help lets you search this guide. The question marks beside fields open relevant instructions.
- About lists the project team and instructor.

Collapse the navigation menu for more space. Scroll inside the setup panel to reach additional fields. Save a report before editing inputs because changes clear the old results.

## Loading real data

1. Open Input and choose Download Sample CSV. Keep its headings and use one row per patient.
2. Enter arrival_time and departure_stage. Use the stage name where the patient left. Fill in the start and end times for each visited stage. Leave unvisited times blank.
3. Use a consistent clock format such as 08:15:30. Keep arrivals in order. Include session_date for multiple dates. Use seconds when available because rounding to minutes can hide short gaps.
4. Upload CSV or XLSX. Scroll sideways in the preview to check all columns. Correct any reported row or column in the original file, then reload.
5. Review the arrival rate and service estimates. Use the file in Simulation and check the stage names and staffing before starting.

The file supplies estimates for new simulated patients. It does not replay the original appointments.

## Config fields explained

- Arrival rate λ is the number entering the clinic per time unit. Enter it once.
- Service rate μ is the number one server can finish per time unit. Two servers at 0.6 each provide a combined rate of 1.2.
- Mean-wise entry uses time per patient. A mean of 2 minutes gives a rate of 1 ÷ 2 = 0.5 per minute.
- Choose one to three stages. A server is a person or station that serves one patient at a time.
- Exit probability is a fraction between 0 and 1. A value of 0.4 gives each eligible patient a 40% chance of leaving after Screening.
- FIFO serves patients in arrival order. With priority enabled, level 1 is highest. Non-preemptive service finishes the current patient. Preemptive service can pause a lower priority patient and resume the remaining work.
- Use Advanced for distribution settings. Follow the field labels for standard deviation, shape or bounds. Use consistent time units.

## Choosing a distribution

Exponential allows variable gaps or service times. Deterministic uses a fixed time. Uniform uses a range. Gamma and lognormal can represent many short times and a few long ones. Normal uses a mean and standard deviation.

For uploaded data, MLE uses the reciprocal of the average gap within sessions. Add the gaps and divide by their count. For gaps of 1, 2 and 3 minutes, the mean is 2 and λ is 0.5 per minute.

The app reads session dates from the file automatically. Overnight gaps are excluded from the arrival rate. Choose minutes, seconds or hours for manual entry.

Chi-square compares observed counts with expected counts. A p-value below 0.05 rejects the fit at the 5% level. A larger value does not prove a perfect match. If no family passes, check the data, time precision and sample size before choosing a model manually.

## Step-by-step run

1. Check that every stage has enough capacity. The load ρ is the expected stage arrival rate divided by the combined service rate. The app requires ρ below 1.
2. Leave Use a fixed seed off for a fresh random sequence. To repeat a run, enter the seed shown in its results and keep the inputs unchanged.
3. Start the calculation. The app automatically records a detailed event trace.

The cumulative probability (CP) table adds Poisson probabilities starting at zero. The first count that rounds to 1.000000000 is the patient limit. At λ = 2.89 per minute this is 18 patients. A different seed can change the timings without changing that count.

The simulation finishes after the final patient leaves. Operating time includes the gap before the first arrival. You do not need to enter a duration.

## Reading the results

| Measure | Meaning |
|---|---|
| Arrived and completed | Patients entering and finishing their routes |
| Wq | Average minutes waiting, excluding service |
| W | Average minutes from arrival to exit |
| Lq | Average number waiting over time |
| Utilisation | Share of server time spent busy |
| Throughput | Completed patients divided by operating minutes |

Compare waits and utilisation by stage. A long queue and a consistently busy stage are reasons to test extra staffing. Repeat with several seeds before drawing conclusions.

- Open the CP tables for probabilities, sampled gaps, service times, random draws and changes to the future event list.
- Open Patient Gantt to follow a patient. Server Gantt shows busy intervals for each server.
- Queue length shows how many people waited at each time. The waiting time histogram groups patients by how long they waited.
- In patient records, zero means no wait. N/A means the stage was not visited.
- In Event Trace, ROUTE shows the transfer between stages. A transfer and the next service can happen in the same minute.

## Theory

Choose M/M for exponential gaps and service, M/G for exponential gaps with general service, or G/G for general gaps and service. One server is the default. Check Use multiple servers to select 2 to 5.

Enter total arrivals and service per server. Select a time unit. For general distributions enter the requested variability. Read the worked substitutions and formula sheet.

M/M uses Erlang C. M/G with one server uses Pollaczek–Khinchine. Other general models show estimates. A short simulation can differ from steady-state theory.

## Presets

Save a preset to reuse your settings. Select it in Data to load it. Check that any linked file is still available. Use Manage presets to rename or remove saved configurations. Clear All resets the current setup.

## Calculations and reports

Open View Calculations for the formulas and substituted values. Choose Export PDF Report and a destination. Keep the checkbox selected for patient records, timelines, random draws and event details. Clear it for summary results, calculations and the CP table. Choose a writable folder and close any previous copy before replacing it.

## Troubleshooting

- Start is disabled. Read the warning and fix the named field. Check the rate units and server counts first.
- Load is 100% or higher. Check for data errors. If the rates are correct, test more servers or faster service.
- A file does not load. Compare its headings with the sample. Check missing times and time order.
- Results repeat. Check whether a fixed seed is enabled or the timings are deterministic.
- A table is wider than the screen. Collapse the menu and use the horizontal scrollbar.

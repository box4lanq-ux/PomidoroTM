# PomidoroTM

A small Windows desktop Pomodoro timer (WPF, C#, .NET Framework 3.5).

## Features

- **Countdown timer** with Start, Stop (pause) and Reset. The time left also shows in the title bar and taskbar.
- **Full Pomodoro cycle:** work, short break, work, short break, ... then a long break, repeating.
  The app plays a sound and shows a popup at the end of each phase, and the next phase starts when you click OK.
- **Editable settings**, checked as you type:

  | Setting                        | Default | Allowed   |
  |--------------------------------|---------|-----------|
  | Timer (work session)           | 25 min  | 1-180 min |
  | Break (short break)            | 5 min   | 1-180 min |
  | Short breaks before long break | 2       | 0-20      |
  | Long break                     | 20 min  | 1-180 min |

  Settings are used when you press **Start** on a new cycle. While a cycle is running or paused they are locked;
  press **Reset** to change them.
- **Task list:** add tasks (type a name and press Enter), select the one you're working on, and each finished
  work session adds a pomodoro to it.
- **Completed today** counter, which starts from 0 each new day.
- **Saved between runs:** tasks, the selected task, settings and today's count are stored in
  `%AppData%\PomidoroTM\data.xml`. Delete that file to start fresh.

## Keyboard shortcuts

| Keys          | Action                                                                  |
|---------------|-------------------------------------------------------------------------|
| Ctrl+S        | Start a new cycle, or resume a paused one                               |
| Ctrl+P        | Pause the timer                                                         |
| Esc           | Ask to stop the current cycle, or ask to close the app if none is running |
| Esc, Esc      | Close the app straight away (two presses within half a second)          |

## Building and running

1. Open `PomidoroTM.sln` in Visual Studio.
2. Press **F5** to build and run (or **Ctrl+F5** to run without the debugger).

The built app is `PomidoroTM\bin\Debug\PomidoroTM.exe` (or `bin\Release` for a Release build). It only needs
the .NET Framework, which is included with Windows.

## Project layout

| File                       | Purpose                                                          |
|----------------------------|------------------------------------------------------------------|
| `PomidoroTM/Window1.xaml`    | The window layout: timer, buttons, settings and task list.       |
| `PomidoroTM/Window1.xaml.cs` | Timer, cycle logic, settings validation and task list handling. |
| `PomidoroTM/SavedData.cs`    | The task item, the saved-data model and loading/saving to XML.  |
| `PomidoroTM/App.xaml`        | Application entry point; opens `Window1`.                       |

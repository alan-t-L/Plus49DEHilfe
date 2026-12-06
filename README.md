# Plus49DEHilfe

Plus49DEHilfe is a Windows Forms application that runs in the system tray and
opens a German-character reference table on demand. It uses the same
Plus49DEHilfe icon in the executable, reference window, and tray.

## Requirements

- Windows 10 or later
- .NET 10 SDK

## Build and run

From this folder, run:

```powershell
dotnet restore
dotnet build
dotnet run
```

## Keyboard shortcut and reference table

Press **Ctrl + Alt + NumPad 4**, then press **NumPad 9** while still holding
Ctrl and Alt. Num Lock must be enabled, and both digits must be entered using
the numeric keypad (not the top-row number keys). The sequence opens a
non-modal reference window with **Ä/ä, Ö/ö, Ü/ü**, and **ß**, their names, and
their Alt-code combinations.

The tray menu also provides **Show German Characters** and **Exit**.
Right-click a character row to copy that character, or select a row and press
**Ctrl+C**. The status line confirms a successful copy.

Only one copy runs per Windows logon session. Launching the app again signals
the running copy to show the reference window. Application exceptions are
logged to `%LOCALAPPDATA%\Plus49DEHilfe\app.log`; keyboard input and copied
character contents are not logged.

The reference window sizes itself using its current font and display scaling,
shows all table rows and columns without scrollbars at its minimum size, and
can be resized larger.

## Self-contained Windows x64 distribution

Publish a self-contained Release build with:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

The output is written to
`bin\Release\net10.0-windows\win-x64\publish`. Distribute the complete
published folder, including `Plus49DEHilfe.exe`, its runtime files,
`Plus49DEHilfe.ico`, and this README. The self-contained build does not require
the .NET runtime to be installed separately.

## Windows input-hook note

The application installs a low-level keyboard hook to recognize only the
specified shortcut. It does not record, consume, or suppress keystrokes.
Windows normally does not require administrator permission for this
same-user hook. Security or antivirus software may still display a notice
because the application monitors keyboard input globally.

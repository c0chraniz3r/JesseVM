# Build and design

Use PowerShell 7, the .NET 10 x64 SDK, Windows tar.exe and an extracted Windows QEMU package. Restore requires the NuGet packages or a populated cache. No SDK is required on the target.

    ./Build.ps1 -Qemu C:\Tools\qemu -Out C:\Builds\JesseRelease

Use a fresh absolute output directory outside the source. The script publishes self-contained win-x64, copies the PC engine and notices, runs integration tests, then creates portable and source archives. The engine directory must have the same layout as the pinned build in THIRD-PARTY.md. Recheck licenses, firmware and dependency inventory on any upgrade. Regenerate icon files with assets/Icon.ps1 on Windows.

For development run dotnet build and place the engine under the output folder or select it in Engine. Run the published executable with --test followed by an absolute QEMU directory and wait for its exit code. Test logs go to the working directory and fixtures remain under the Windows temporary directory for inspection. JESSEVM_TEST_DISPLAY=1 enables SDL in tests. The --smoke argument opens and closes the library and wizard.

## Code map

- Engine.cs defines immutable machine records, validation, process invocation via ArgumentList, QCOW2 header checks, disk operations and serialized QMP request/reply handling.
- Program.cs defines the Avalonia application, view helpers and GuestViewModel. LibraryWindow.cs builds the library view and refreshes from view models. Wizard.cs constructs the five-step form. Operations.cs owns power and snapshot actions. Backup.cs copies offline disk state. Views use code-based Avalonia controls and explicit refreshes. Orchestration still lives partly in view code.
- Each guest uses virtual-machines/GUID/machine.json and system.qcow2. A temporary JSON file is renamed into place. Registration follows successful disk creation. Paths below the portable root are relative. Never use a display name as a filesystem path. Session locks span the emulator lifetime. External disk writers must also respect QEMU locking.
- tests/Checks.cs runs real engine integration checks. tests/Iso.cs builds the El Torito fixture. Example records illustrate the schema only and contain no disks.

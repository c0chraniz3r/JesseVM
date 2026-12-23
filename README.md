# JesseVM 0.1.0 • Windows x64 preview

A simpler way to experience virtualization. Created by Jesse Cochran.

## Your first guest

1. Extract the entire portable ZIP into a writable folder. Keep JesseVM.exe together with its DLLs and qemu directory. Open JesseVM.exe. No account, installer, elevation or runtime download is required for TCG.
2. Choose **New**. Name the machine and choose a preset. Use x64 for most current Linux distributions. For a DOS floppy, choose MS-DOS and Software.
3. Choose your own bootable ISO or floppy IMG/IMA. Leave the field empty for an existing bootable disk. The path points to the original file. Keep the file available while attached.
4. Review RAM, cores and acceleration. Leave memory available for Windows. Automatic checks Windows Hypervisor Platform and the emulator. If initialization fails, retry with Software. JesseVM does not change Windows features.
5. Choose disk capacity. Dynamic storage grows as you write. Reserving the full amount takes longer. Leave NAT enabled for ordinary guest internet access or turn it off to disconnect. Enter both TCP ports only if needed. For example host 2222 and guest 22 maps localhost:2222 to a guest SSH server.
6. Review and select **Start virtual machine after creation.** Follow the installer in QEMU's separate window. Install to the virtual hard drive. After installation, shut down, open Settings and clear the installer field. A mounted image boots first once per launch when selected.
7. In the SDL display use Ctrl+Alt+G to release capture and Ctrl+Alt+F to toggle fullscreen where supported. Switch to JesseVM to pause, reset, send Ctrl+Alt+Delete or swap an ISO for this session. Restart discards unsaved work. Stop requests ACPI shutdown. Some guests ignore it. Prefer shutting down inside the guest. Force power off can corrupt data.

## Manage machines

- **Import** converts one standalone VDI, VHD, VHDX, RAW, IMG or QCOW2 into an independent QCOW2. Select only trusted files. No controller settings, snapshots or other disks transfer. The guest needs BIOS boot and IDE support. Reconfigure drivers and networking if needed. Original files stay in place.
- **Snapshots** works while powered off. Restoring discards subsequent changes. Internal snapshots disappear with the disk. **Clone** copies the current disk state with a fresh MAC and no forwarded ports.
- **Back up** saves settings and disk including internal snapshots under backups. Copy the completed directory to another drive for independent protection. **Restore** selects that directory and creates a new machine, clearing installer and forwarding settings. External media is excluded.
- **Delete** moves the guest directory into Trash. To undo, close JesseVM and move that directory back under virtual-machines. Only empty Trash when certain you no longer need those machines.
- Close all guests before moving JesseVM. Copy the entire tree. Installers outside this tree may need to be selected again. Upgrade into a fresh directory and transfer virtual-machines, backups and config while stopped. Keep your previous copy until verified.
- **Engine** changes appearance or selects a trusted local QEMU directory. Check engine writes capabilities to config. Only select trusted executables. Do not treat a VM as an absolute security boundary.

Manager shortcuts include Ctrl+N, Ctrl+I, Ctrl+Enter, Ctrl+P, Ctrl+Shift+S (snapshot manager), F2 (edit), F5 (reload while idle) and Delete. Diagnostics are under logs. For startup errors check startup-error.txt. If a disk is missing, reconnect its drive or restore a backup. Do not replace it with an empty file.

Read LIMITATIONS.md before relying on the preview. No OS images are included.

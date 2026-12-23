# Preview scope and verification

This is a Windows x64 development build. Keep independent backups. It has no installer or signing certificate. Repackaging for public distribution requires a dependency and source compliance review.

## Verified during development

The application and wizard opened and closed on the build host. Real QEMU processes ran concurrently using TCG with headless and SDL displays. The x86 floppy and x64 El Torito ISO tests execute a tiny original boot sector and check the CPU halt address. Tests cover QMP negotiation, pause, resume, reset, quit, optical swap, exclusive manager locks, QCOW2 snapshot create/apply/delete commands, clone consistency checks, RAW conversion with byte comparison, and rejection of missing or backed images. Snapshot rollback of modified guest data has not been verified.

## Still needs testing

No full OS installation has been tested. FreeDOS, MS-DOS, Windows 98, XP, 7, 10, 11, Ubuntu, Debian, Mint and FreeBSD all remain unverified. Presets are suggestions. No WHPX execution, ACPI guest response, guest networking, clipboard, end-to-end interactive wizard installation, backup restoration, third-party disk compatibility, low-resource behavior, offline clean Windows 10/11 matrix, physical removable drive test or sustained crash testing is claimed.

## Current limits

- PC BIOS, IDE, x86/x64 only. No UEFI, TPM or Secure Boot. Standard Windows 11 installation requirements are not met. Modern UEFI-only images may fail. Legacy guests may need different hardware. No cycle accuracy.
- Single managed QCOW2 disk per VM. Whole-GiB capacity display rounds imports up. No linked clones, running snapshots, snapshot tree, disk resizing, VMDK, OVF, OVA, VirtualBox XML or arbitrary disk placement. No partial archive imports. Failed operations may leave an unregistered directory without machine.json. Inspect it before manual cleanup.
- SDL owns the display. No integrated viewer, audio controls, guest tools, USB passthrough, live floppy swap, saved RAM state or non-PC packages. Networking is NAT or off with one localhost TCP rule. No bridging, grid layout, configurable hotkeys or installer.
- Run one manager per library. QMP uses private child pipes and periodic status queries. No reconnection to orphaned processes. After a crash verify QEMU has exited before touching files. Never edit active disk images externally. Use trusted local files only. Image format validation is not a sandbox.
- The app runs locally. NAT allows guest network access. Logs and configuration can contain local paths. Files are not encrypted.

# Third-party software

JesseVM is independent of QEMU, Oracle and VMware. Its MIT license applies to JesseVM only.

QEMU 11.2.0 (v11.2.0-12142-g6a538989ad), Stefan Weil Windows [build 20261218](https://qemu.weilnetz.de/w64/qemu-w64-setup-20261218.exe), extracted without running the installer. SHA-512 ce9e978ccf715a9cb987c7097ce7e99eb60567af771672eb215895943e89e3e0fa86dafa21394cd4dcfcb9b3f796515c43daa3dd1bef8983917bcc0466a6d2c8. QEMU copyright Fabrice Bellard and contributors, GPL v2 and component-specific terms. See qemu/COPYING and COPYING.LIB. [Publisher](https://qemu.weilnetz.de/w64/) and [source and build recipes](https://github.com/stweil/qemu/tree/ar7). Match revision 6a538989ad before redistribution.

PC firmware includes [SeaBIOS](https://www.seabios.org/) and [iPXE](https://ipxe.org/). See QEMU roms and firmware projects. SDL, GLib, GTK, libslirp and other Windows dependencies retain their licenses. See licenses/engine-files.txt and [MSYS2 packages](https://packages.msys2.org/).

.NET 10 runtime by Microsoft and contributors. Avalonia 11.3.9 and MicroCom.Runtime 0.11.0, MIT. SkiaSharp 2.88.9, HarfBuzzSharp 8.3.1.1, Skia, HarfBuzz and ANGLE retain their notices. See licenses and JesseVM.deps.json.

This private development build includes available notices. The source ZIP covers the manager. Exact corresponding sources and all downstream license texts for the engine, DLLs and firmware have not been assembled or audited. Before publishing provide matching source, patches, build instructions and applicable notices. Project links alone do not constitute a complete source package.

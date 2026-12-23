param([Parameter(Mandatory)][string]$Qemu,[string]$Out="$PSScriptRoot/dist",[string]$Dotnet="dotnet")
$ErrorActionPreference='Stop'
$Qemu=(Resolve-Path $Qemu).Path
$app=Join-Path $Out JesseVM
# Don't distribute a user's existing library or preferences.
if(Test-Path $app){throw "Use a fresh output directory."}
& $Dotnet publish "$PSScriptRoot/JesseVM.csproj" -c Release -r win-x64 --self-contained true -p:UseSharedCompilation=false -o $app
if($LASTEXITCODE){throw "Build failed"}
foreach($folder in "qemu","config","virtual-machines","screenshots","backups","logs","licenses"){
    New-Item -ItemType Directory "$app/$folder" | Out-Null
}
foreach($pattern in "*.dll","COPYING*","VERSION","qemu-img.exe","qemu-system-i386.exe","qemu-system-x86_64.exe"){
    Copy-Item "$Qemu/$pattern" "$app/qemu"
}
New-Item -ItemType Directory "$app/qemu/share" | Out-Null
foreach($pattern in "bios*.bin","vgabios*.bin","kvmvapic.bin","linuxboot_dma.bin","multiboot_dma.bin","*.rom","keymaps","edk2-licenses.txt"){
    Copy-Item "$Qemu/share/$pattern" "$app/qemu/share" -Recurse
}
Copy-Item "$PSScriptRoot/licenses/*" "$app/licenses" -Recurse
Copy-Item "$PSScriptRoot/*.md","$PSScriptRoot/LICENSE","$PSScriptRoot/assets/JesseVM.ico" $app
Push-Location $Out
try {
    $p=Start-Process -FilePath "$app/JesseVM.exe" -ArgumentList "--test",('"' + "$app/qemu" + '"') -WorkingDirectory $Out -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode){throw "Engine tests failed. See test.log"}
    Copy-Item test.log "$PSScriptRoot/tests/latest-results.txt"
    tar.exe -a -cf JesseVM-Portable-x64.zip JesseVM
    if($LASTEXITCODE){throw "Archive failed"}
}finally{Pop-Location}
Copy-Item "$PSScriptRoot/assets/JesseVM.ico","$PSScriptRoot/assets/JesseVM.png" $Out
$files=Get-ChildItem -Path "$PSScriptRoot/*.cs","$PSScriptRoot/*.md","$PSScriptRoot/*.csproj","$PSScriptRoot/*.ps1" -Name
tar.exe -a -cf "$Out/JesseVM-Source.zip" -C $PSScriptRoot assets licenses tests $files LICENSE examples
if($LASTEXITCODE){throw "Source archive failed"}

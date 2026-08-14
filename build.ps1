$ErrorActionPreference = "Stop"

$projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$asset = Join-Path $projectDir "assets\pet-spritesheet.png"
$singingAsset = Join-Path $projectDir "assets\singing-mouth-frames.png"
$icon = Join-Path $projectDir "assets\stefanie.ico"
$manifest = Join-Path $projectDir "Stefanie.exe.manifest"
$dist = Join-Path $projectDir "dist"
$output = Join-Path $dist "Stefanie.exe"
$setupOutput = Join-Path $dist "Stefanie-Setup.exe"
$presentationCore = "$env:WINDIR\Microsoft.NET\assembly\GAC_64\PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll"
$presentationFramework = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll"
$windowsBase = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll"
$systemXaml = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Xaml\v4.0_4.0.0.0__b77a5c561934e089\System.Xaml.dll"

if (-not (Test-Path -LiteralPath $compiler)) {
    throw "找不到 Windows C# 编译器：$compiler"
}
if (-not (Test-Path -LiteralPath $asset)) {
    throw "找不到角色图片：$asset"
}
if (-not (Test-Path -LiteralPath $singingAsset)) {
    throw "找不到歌唱嘴型动画：$singingAsset"
}
if (-not (Test-Path -LiteralPath $icon)) {
    throw "找不到程序图标：$icon"
}
if (-not (Test-Path -LiteralPath $manifest)) {
    throw "找不到 DPI manifest：$manifest"
}
if (-not (Test-Path -LiteralPath $dist)) {
    New-Item -ItemType Directory -Path $dist | Out-Null
}

& $compiler `
    /nologo `
    /target:winexe `
    /codepage:65001 `
    /optimize+ `
    /platform:anycpu `
    /win32icon:"$icon" `
    /win32manifest:"$manifest" `
    /out:"$output" `
    /resource:"$asset",KeyboardPet.Spritesheet.png `
    /resource:"$singingAsset",KeyboardPet.SingingMouth.png `
    /reference:"$presentationCore" `
    /reference:"$presentationFramework" `
    /reference:"$windowsBase" `
    /reference:"$systemXaml" `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    (Join-Path $projectDir "KeyboardPet.cs") `
    (Join-Path $projectDir "KeyboardPet.Animation.cs") `
    (Join-Path $projectDir "KeyboardPet.Music.cs") `
    (Join-Path $projectDir "KeyboardPet.Bubble.cs") `
    (Join-Path $projectDir "KeyboardPet.Settings.cs") `
    (Join-Path $projectDir "KeyboardPet.Window.cs") `
    (Join-Path $projectDir "KeyboardPet.SingleInstance.cs") `
    (Join-Path $projectDir "PetInteraction.cs") `
    (Join-Path $projectDir "PetRuntime.cs") `
    (Join-Path $projectDir "PetShell.cs")

if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出代码：$LASTEXITCODE"
}

& $compiler `
    /nologo `
    /target:winexe `
    /codepage:65001 `
    /optimize+ `
    /platform:anycpu `
    /win32icon:"$icon" `
    /out:"$setupOutput" `
    /resource:"$output",Stefanie.Payload.exe `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:Microsoft.CSharp.dll `
    (Join-Path $projectDir "Installer.cs")

if ($LASTEXITCODE -ne 0) {
    throw "安装包编译失败，退出代码：$LASTEXITCODE"
}

Write-Host "已生成：$output"
Write-Host "已生成：$setupOutput"

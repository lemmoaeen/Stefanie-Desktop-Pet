param(
    [switch]$Integration,
    [switch]$Lifecycle
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$testOutput = Join-Path $env:TEMP "DesktopPet.Tests.exe"

& $compiler /nologo /target:exe /codepage:65001 /out:$testOutput `
    /reference:System.Drawing.dll `
    (Join-Path $root "PetRuntime.cs") `
    (Join-Path $root "tests\DesktopPet.Tests.cs")
if ($LASTEXITCODE -ne 0) { throw "Test program compilation failed" }
& $testOutput $root
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }

if ($Integration) {
    powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "build.ps1")
    $applications = @(@("Stefanie", (Join-Path $root "dist\Stefanie.exe")))
    $haerinBuild = Join-Path $root "Haerin\build.ps1"
    if (Test-Path -LiteralPath $haerinBuild) {
        powershell -NoProfile -ExecutionPolicy Bypass -File $haerinBuild
        $applications += ,@("Haerin", (Join-Path $root "Haerin\dist\Haerin.exe"))
    }
    foreach ($application in $applications) {
        $name = $application[0]
        $exe = $application[1]
        $before = @(Get-Process -Name $name -ErrorAction SilentlyContinue).Count
        Start-Process -FilePath $exe
        Start-Sleep -Milliseconds 900
        Start-Process -FilePath $exe
        Start-Sleep -Milliseconds 900
        $after = @(Get-Process -Name $name -ErrorAction SilentlyContinue).Count
        if ($after -gt [Math]::Max(1, $before)) {
            throw "$name launched more than one instance"
        }
        Get-Process -Name $name -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -eq $exe } | Stop-Process
    }
}

if ($Lifecycle) {
    $tracePath = Join-Path $env:TEMP "DesktopPet-Lifecycle-Test.log"
    Set-Content -Path $tracePath -Value "start" -Encoding ASCII
    Write-Host "Lifecycle: preparing sandbox installer"
    $sandboxName = "StefanieLifecycleTest"
    $sandboxRoot = Join-Path $env:TEMP ($sandboxName + "-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $sandboxRoot | Out-Null
    try {
        $source = Get-Content -Raw -Encoding UTF8 (Join-Path $root "Installer.cs")
        $source = $source.Replace("Stefanie", $sandboxName)
        $sourcePath = Join-Path $sandboxRoot "Installer.cs"
        [IO.File]::WriteAllText($sourcePath, $source, (New-Object Text.UTF8Encoding($false)))
        $setup = Join-Path $sandboxRoot ($sandboxName + "-Setup.exe")
        $payloadPath = Join-Path $root 'dist\Stefanie.exe'
        $resourceArgument = '/resource:"{0}",{1}.Payload.exe' -f `
            $payloadPath, $sandboxName
        & $compiler /nologo /target:winexe /codepage:65001 /out:$setup `
            $resourceArgument `
            /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
            /reference:Microsoft.CSharp.dll $sourcePath
        if ($LASTEXITCODE -ne 0) { throw "Sandbox installer compilation failed" }
        Add-Content $tracePath "compiled"
        Write-Host "Lifecycle: first install"
        $installProcess = Start-Process -FilePath $setup `
            -ArgumentList '/silent' -Wait -PassThru
        if ($installProcess.ExitCode -ne 0) { throw "First install failed" }
        Add-Content $tracePath "installed"
        $installDir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) $sandboxName
        if (-not (Test-Path (Join-Path $installDir ($sandboxName + '.exe')))) {
            throw "Install test failed"
        }
        $settingsPath = "HKCU:\Software\${sandboxName}DesktopPet"
        & reg.exe add "HKCU\Software\${sandboxName}DesktopPet" `
            /v UpgradeMarker /t REG_DWORD /d 73 /f | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Could not create upgrade marker" }
        Write-Host "Lifecycle: upgrade install"
        $upgradeProcess = Start-Process -FilePath $setup `
            -ArgumentList '/silent' -Wait -PassThru
        if ($upgradeProcess.ExitCode -ne 0) { throw "Upgrade install failed" }
        Add-Content $tracePath "upgraded"
        $marker = Get-ItemPropertyValue -Path "HKCU:\Software\${sandboxName}DesktopPet" -Name UpgradeMarker
        if ($marker -ne 73) { throw "Upgrade did not preserve settings" }
        Write-Host "Lifecycle: uninstall"
        $uninstallProcess = Start-Process `
            -FilePath (Join-Path $installDir 'Uninstall.exe') `
            -ArgumentList '/uninstall /quiet' -Wait -PassThru
        Add-Content $tracePath "uninstall-started"
        $deadline = [DateTime]::UtcNow.AddSeconds(12)
        while ((Test-Path $installDir) -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 250
        }
        if (Test-Path $installDir) { throw "Uninstall did not clean install directory" }
        if (Test-Path "HKCU:\Software\${sandboxName}DesktopPet") {
            throw "Uninstall did not clean settings"
        }
        Add-Content $tracePath "passed"
    } finally {
        Remove-Item -LiteralPath $sandboxRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "All automated tests passed"

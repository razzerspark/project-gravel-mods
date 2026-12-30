# Builds Project Gravel on a normal Windows PC. Start it with build.bat, one folder up.
#   build.bat         the app. Needs nothing installed: every Windows PC has the compiler for it
#   build.bat mods    the app and the game mods. The mods need g++ (see docs/BUILD.md)
#   build.bat release        gets a release ready on this PC, for everybody. "release beta": test versions only. It publishes nothing
#   build.bat live           are the files on GitHub the ones that lie here?
#   build.bat game    after an update of Dirt Town: where the places that the mods use have gone (see docs/GAME-UPDATE.md)
#   build.bat test    the app, then every check: updates, settings, backups and more. Your game and settings are not touched
# Everything lands in source/out. Nothing outside that folder is changed.
param([string]$What = "", [string]$Where = "")
$ErrorActionPreference = "Stop"
$source = Split-Path -Parent $PSScriptRoot
$repo = Split-Path -Parent $source
$app = Join-Path $source "app"
$out = Join-Path $source "out"
$work = Join-Path $out "work"
$plain = New-Object System.Text.UTF8Encoding($false)

function Stop-Build([string]$why) {
    Write-Host ""
    Write-Host "STOPPED: $why" -ForegroundColor Red
    exit 1
}

function Get-Sha256([string]$file) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($file))) -replace "-", "").ToLower() }
    finally { $sha.Dispose() }
}

# The texts: words.txt holds one text a line, English|German|French. The app wants one list for each language.
function Write-Languages {
    $german = New-Object System.Text.StringBuilder
    $french = New-Object System.Text.StringBuilder
    $seen = @{}
    $number = 0
    foreach ($line in [IO.File]::ReadAllLines((Join-Path $source "lang/words.txt"))) {
        $number++
        if ($line.Trim() -eq "") { continue }
        $part = $line.Split("|")
        if ($part.Length -ne 3 -or $part[0] -eq "" -or $part[1] -eq "" -or $part[2] -eq "") { Stop-Build "lang/words.txt line ${number}: it must be English|German|French." }
        $marks = $part | ForEach-Object { $_.Split("#").Length }
        if ($marks[0] -ne $marks[1] -or $marks[0] -ne $marks[2]) { Stop-Build "lang/words.txt line ${number}: the number of # signs must be the same in all three languages." }
        $key = "k" + [BitConverter]::ToString($plain.GetBytes($part[0]))
        if ($seen.ContainsKey($key)) { Stop-Build "lang/words.txt line ${number}: this text is in the list twice." }
        $seen[$key] = $true
        [void]$german.Append($part[0] + "|" + $part[1] + "`n")
        [void]$french.Append($part[0] + "|" + $part[2] + "`n")
    }
    [IO.File]::WriteAllText((Join-Path $work "de.txt"), $german.ToString(), $plain)
    [IO.File]::WriteAllText((Join-Path $work "fr.txt"), $french.ToString(), $plain)
}

function Find-CSharp {
    if ($env:WINDIR) {
        foreach ($folder in "Framework64", "Framework") {
            $file = Join-Path $env:WINDIR "Microsoft.NET/$folder/v4.0.30319/csc.exe"
            if (Test-Path $file) { return $file }
        }
    }
    $mono = Get-Command mcs -ErrorAction SilentlyContinue      # on Linux
    if ($mono) { return $mono.Source }
    Stop-Build "the C# compiler of Windows was not found. .NET Framework 4 is missing on this PC."
}

function Build-App([switch]$Checks, [string]$Side = "") {      # Side: the app of a release, "public" or "beta"
    if ($Checks) { Write-Host "Building the checks..." } elseif ($Side -ne "") { Write-Host "Building the app ($Side)..." } else { Write-Host "Building the app..." }
    Write-Languages
    $listFile = Join-Path $repo "mods.json"
    $places = @($repo)
    if ($Side -ne "") {
        $listFile = Join-Path $work "$Side.json"
        $places = @((Join-Path $work $Side), $(if ($Side -eq "beta") { Join-Path $repo "beta" } else { $repo }))
    }
    $list = [IO.File]::ReadAllText($listFile) | ConvertFrom-Json

    $lines = New-Object System.Collections.Generic.List[string]
    $target = Join-Path $out "Project Gravel DEV.exe"
    $kind = "-target:winexe"
    if ($Checks) {
        $target = Join-Path $work "checks.exe"
        $kind = "-target:exe"
        $lines.Add("-define:TEST")
        $lines.Add("-main:RunTests")
    }
    if ($Side -ne "") {
        $target = Join-Path $work "$Side.exe"
        if ($Side -eq "beta") { $lines.Add("-define:BETA") }
    }
    foreach ($option in "-nologo", $kind, "-optimize+", "-platform:anycpu", "-codepage:65001", "-warn:0") { $lines.Add($option) }
    $lines.Add("-out:`"$target`"")
    $lines.Add("-win32icon:`"$(Join-Path $app 'app.ico')`"")
    foreach ($name in "System", "System.Core", "System.Drawing", "System.Windows.Forms", "System.Web.Extensions", "System.IO.Compression", "System.Security") { $lines.Add("-r:$name.dll") }

    # What is packed into the exe: the list of mods, the released mods and the loader, pictures, fonts, texts, the Live Dash page
    $packed = Join-Path $work "mods.json"
    Copy-Item $listFile $packed -Force
    $lines.Add("-res:`"$packed`",mods.json")
    foreach ($item in @($list.mods) + @($list.loader)) {
        $file = $places | ForEach-Object { Join-Path $_ $item.file } | Where-Object { Test-Path $_ } | Select-Object -First 1
        if (-not $file) { Stop-Build "$($item.file) is missing. Get a fresh copy of the project." }
        if ((Get-Sha256 $file) -ne $item.sha256) { Stop-Build "$($item.file) is not the released file. Get a fresh copy of the project." }
        $lines.Add("-res:`"$file`",$(Split-Path -Leaf $file)")
    }
    $lines.Add("-res:`"$(Join-Path $app 'app.ico')`",app.ico")
    foreach ($folder in "fonts", "res") {
        foreach ($file in Get-ChildItem (Join-Path $app $folder) -File | Sort-Object Name) { $lines.Add("-res:`"$($file.FullName)`",$($file.Name)") }
    }
    foreach ($name in "de.txt", "fr.txt") { $lines.Add("-res:`"$(Join-Path $work $name)`",$name") }
    foreach ($name in "index.html", "preview.html", "css/dash.css", "js/old.js", "js/vehicles.js", "js/adapter.js", "js/dash.js", "js/map.js", "js/phone.js", "js/custom.js", "js/grade.js", "js/explain.js", "js/design.js", "css/design.css", "css/custom.css", "assets/icon.svg", "assets/icon.png") {
        $lines.Add("-res:`"$(Join-Path $app "dash/$name")`",dash/$name")
    }
    foreach ($file in Get-ChildItem $app -Filter *.cs -File | Sort-Object Name) { $lines.Add("`"$($file.FullName)`"") }
    if ($Checks) { foreach ($file in Get-ChildItem (Join-Path $source "tests") -Filter *.cs -File | Sort-Object Name) { $lines.Add("`"$($file.FullName)`"") } }

    # On Linux: against the exact .NET Framework that Windows has. Without this the app uses things that Windows does not know, and closes at once there (3.5.13)
    $compiler = Find-CSharp
    if ((Split-Path -Leaf $compiler) -eq "mcs") { $lines.Insert(0, "-sdk:4.6.2-api") }
    $answers = Join-Path $work "app.rsp"
    [IO.File]::WriteAllLines($answers, $lines, (New-Object System.Text.UTF8Encoding($true)))
    & $compiler "@$answers"
    if ($LASTEXITCODE -ne 0) { Stop-Build "the app has mistakes. They are listed above: file, line and what is wrong." }
    if ($Side -ne "") { Write-Host "  done" -ForegroundColor Green; return }
    if (-not $Checks) { Write-Host "  done: out/Project Gravel DEV.exe" -ForegroundColor Green; return }
    Write-Host ""
    if ($env:WINDIR) { & $target $repo } else { & mono $target $repo }
    if ($LASTEXITCODE -ne 0) { Stop-Build "some checks failed. They are listed above. Please do not send this change yet." }
}

function Build-Mods {
    $compiler = $null
    foreach ($name in "x86_64-w64-mingw32-g++", "g++") {
        $found = Get-Command $name -ErrorAction SilentlyContinue
        if ($found) { $compiler = $found.Source; break }
    }
    if (-not $compiler) { Stop-Build "the mods need g++, which was not found. docs/BUILD.md says how to get it. If you just installed it, open a new window first." }
    $kind = & $compiler -dumpmachine
    if ($kind -notlike "x86_64*mingw*") { Stop-Build "this g++ is for $kind. The mods need the 64-bit Windows one, see docs/BUILD.md." }

    $mods = Join-Path $source "mods"
    foreach ($file in Get-ChildItem $mods -Filter *.cpp -File | Sort-Object Name) {
        $id = $file.BaseName
        Write-Host "Building the mod $id..."
        $folder = Join-Path $out "mods/$id"
        [void](New-Item -ItemType Directory -Force $folder)
        $dll = Join-Path $folder "$id.dll"
        $options = @("-O2", "-Wall", "-Wextra", "-Wno-cast-function-type", "-shared", "-static", "-s", "-I`"$mods/sdk`"")
        if ($id -eq "host_tools") {      # draws its own card, with the same Dear ImGui as the game
            $options += "-I`"$mods/imgui`"", "-DIMGUI_USER_CONFIG=\`"imconfig_game.h\`"", "-fno-exceptions", "-fno-rtti", "-std=c++20", "-fwhole-program", "-fno-threadsafe-statics", "-Wno-missing-field-initializers"
        } else { $options += "-std=c++17" }
        $options += "`"$($file.FullName)`"", "-o", "`"$dll`""
        $answers = Join-Path $work "$id.rsp"
        [IO.File]::WriteAllText($answers, (($options -join "`n") -replace "\\(?!`")", "/"), $plain)
        & $compiler "@$answers"
        if ($LASTEXITCODE -ne 0) { Stop-Build "the mod $id has mistakes. They are listed above." }
        Copy-Item (Join-Path $mods "$id.mod.toml") (Join-Path $folder "mod.toml")
        if ($id -eq "site_paint") { Copy-Item (Join-Path $mods "site_paint.stamps.txt") (Join-Path $folder "stamps.txt") }
        if ($id -eq "host_tools") { Copy-Item (Join-Path $repo "licenses/Dear-ImGui.txt") (Join-Path $folder "Dear ImGui licence.txt") }
        Write-Host "  done: out/mods/$id" -ForegroundColor Green
    }
}

function Start-Tool([string]$Name, [string[]]$Given) {      # one of the small programs beside this file; its answer is in $LASTEXITCODE
    $tool = Join-Path $work "$Name.exe"
    if (-not (Test-Path $tool)) {
        $compiler = Find-CSharp
        & $compiler -nologo -codepage:65001 -optimize+ "-out:$tool" "-r:System.Web.Extensions.dll,System.IO.Compression.dll" (Join-Path $PSScriptRoot "$Name.cs") | Out-Host
        if ($LASTEXITCODE -ne 0) { Stop-Build "$Name.cs has mistakes. They are listed above." }
    }
    if ($env:WINDIR) { & $tool $Given | Out-Host } else { & mono $tool $Given | Out-Host }
}

function New-Release {
    if ($Where -ne "" -and $Where -ne "beta") { Stop-Build "'release $Where' is not known. Use build.bat release, or build.bat release beta." }
    Build-Mods
    Write-Host "Making the new lists..."
    Start-Tool "Release" @("prepare", $repo, $work, $Where)
    if ($LASTEXITCODE -ne 0) { Stop-Build "nothing was changed." }
    if ($Where -ne "beta") { Build-App -Side "public" }
    Build-App -Side "beta"
    Start-Tool "Release" @("finish", $repo, $work, $Where)
    if ($LASTEXITCODE -ne 0) { Stop-Build "the release is only half done. Throw the changes away with Git and start again." }
    Build-App -Checks
}

if ("", "mods", "test", "game", "release", "live" -notcontains $What) { Stop-Build "'$What' is not known. Use build.bat alone, or with mods, test, game, release or live." }
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
[void](New-Item -ItemType Directory -Force $work)
if ($What -eq "game" -or $What -eq "live") {
    $given = @($source)
    if ($What -eq "live") { $given = @("live", $repo) }
    if ($Where -ne "") { $given += $Where }
    if ($What -eq "game") { Start-Tool "Game" $given } else { Start-Tool "Release" $given }
    $answer = $LASTEXITCODE
    try { Remove-Item $work -Recurse -Force } catch { }
    exit $answer
}
if ($What -eq "release") {
    New-Release
    try { Remove-Item $work -Recurse -Force } catch { }
    Write-Host ""
    Write-Host "The release is ready on this PC. NOTHING is published. docs/RELEASE.md says what comes now." -ForegroundColor Yellow
    exit 0
}
Build-App
if ($What -eq "mods") { Build-Mods }
if ($What -eq "test") { Build-App -Checks }
try { Remove-Item $work -Recurse -Force } catch { }
Write-Host ""
Write-Host "Built. Nobody has tried it in the game yet: that part is yours." -ForegroundColor Yellow

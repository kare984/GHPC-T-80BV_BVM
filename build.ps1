param([string]$Bin=$env:GHPC_BIN)
$ErrorActionPreference='Stop'
$dev=$PSScriptRoot
if(!$Bin){throw 'Pass -Bin or set GHPC_BIN to the folder containing GHPC.exe'}
$game=(Resolve-Path -LiteralPath $Bin).Path
if(!(Test-Path -LiteralPath "$game/GHPC.exe")){throw 'GHPC.exe missing'}
$sdk=(& dotnet --list-sdks | Select-Object -Last 1) -replace '^([^ ]+) \[(.*)\]$','$2\$1'
$compiler=Join-Path $sdk 'Roslyn\bincore\csc.dll'
$managed=Join-Path $game 'GHPC_Data\Managed'
$output=Join-Path $dev 'Staging\Mods\T80BV.dll'
[IO.Directory]::CreateDirectory((Split-Path $output))|Out-Null
$refs=@('UnityEngine.AudioModule.dll','FMODUnity.dll','MemoryPack.Core.dll','Eflatun.SceneReference.dll','UnityEngine.AIModule.dll','Unity.TextMeshPro.dll','UnityEngine.ScreenCaptureModule.dll','mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','Assembly-CSharp.dll','GHPC.Rendering.dll','Unity.Mathematics.dll','Rewired_Core.dll','Newtonsoft.Json.dll','Unity.Addressables.dll','Unity.ResourceManager.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','Unity.Postprocessing.Runtime.dll','UnityEngine.JSONSerializeModule.dll','UnityEngine.ImageConversionModule.dll','UnityEngine.AssetBundleModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.ParticleSystemModule.dll')|ForEach-Object {Join-Path $managed $_}
$refs+=Join-Path $managed 'UnityEngine.TextRenderingModule.dll'
$refs+=@((Join-Path $game 'MelonLoader\net35\MelonLoader.dll'),(Join-Path $game 'MelonLoader\net35\0Harmony.dll'),(Join-Path $game 'MelonLoader\net35\Tomlet.dll'))
foreach($ref in $refs){if(!(Test-Path -LiteralPath $ref)){throw "Reference missing: $ref"}}
$args=@('/nologo','/nostdlib+','/target:library','/langversion:latest','/optimize+','/deterministic+','/nowarn:0649',('/out:"'+$output+'"'))
foreach($res in Get-ChildItem -LiteralPath (Join-Path $dev 'Resources') -File){$args+=('/resource:"'+$res.FullName+'",'+$res.Name)}
$sub='Runtime'
$args+=($refs|ForEach-Object {'/reference:"'+$_+'"'})
$args+=(Get-ChildItem -LiteralPath (Join-Path $dev $sub) -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { '"'+$_.FullName+'"' })
$cache=Join-Path $dev 'Cache'; New-Item -ItemType Directory -Force -Path $cache|Out-Null

$rsp=Join-Path $cache ($sub+'.rsp');$args|Set-Content -LiteralPath $rsp -Encoding UTF8
& dotnet $compiler /noconfig ('@'+$rsp)
if($LASTEXITCODE -ne 0){throw "Compilation failed: $LASTEXITCODE"}
Get-Item -LiteralPath $output|Select-Object FullName,Length

# Build and test

[Overview](../README.md) · [Android releases](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases)

## Verify a download

Download the APK and the matching `.sha256` file. In PowerShell, run this from the download directory. For Discovery, replace the filename with `BangreNeoLab-Discovery-QA.apk`.

```powershell
$apk = 'BangreNeoLab-v1-Release.apk'
$expected = (Get-Content ([IO.Path]::ChangeExtension($apk, 'sha256')) -Raw).Split(' ')[0]
if ((Get-FileHash $apk -Algorithm SHA256).Hash -ne $expected) {
    throw 'Checksum mismatch'
}
```

| Edition | Package | Version code | Android signer |
| --- | --- | --- | --- |
| V1 | `com.bangreneolab.v1` | 1 | Bangre Neo Lab v1 |
| Discovery QA | `com.bangreneolab.discovery` | 7 | Android Debug |

To install over USB with Android platform tools, run `adb install -r BangreNeoLab-v1-Release.apk` or `adb install -r BangreNeoLab-Discovery-QA.apk`. Android requires matching signatures for an in-place update. Use a clean test profile for locally signed builds if your signing key differs.

## Open the Unity projects

1. Install **Unity 6000.6.8f1** in Unity Hub with Android Build Support, OpenJDK, SDK and NDK. Clone the repository with Git. Both projects include their Android ARM64 plugins, model weights and Unity metadata.
2. Add **either** `Discovery` or `V1` as a project in Unity Hub. Allow the package manager to restore dependencies on first open. Switch the build target to Android.
3. Open `Assets/NeoXR/Scenes/StereoBench.unity` in that project. The lab and its controls are assembled at runtime. Press Play for an editor preview.
4. Run **Window → General → Test Runner → EditMode → Run All**. The suites are in [V1](../V1/Assets/NeoXR/Tests) and [Discovery](../Discovery/Assets/NeoXR/Tests).

## Build a local APK

Close the project in Unity before starting a batch build. Run PowerShell from the repository root with an activated Unity installation. Select one edition per run. V1 stores its build entry point outside Assets, so the script copies it into the editor folder on first use.

```powershell
$edition = 'Discovery'  # or 'V1'
$project = (Resolve-Path $edition).Path
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.6.8f1/Editor/Unity.exe'
if ($edition -eq 'V1' -and !(Test-Path V1/Assets/Editor/KM7Build.cs)) {
    Copy-Item V1/Tools/KM7Build.cs V1/Assets/Editor/KM7Build.cs
}
New-Item -ItemType Directory -Force "$project/Builds" | Out-Null
$env:BNL_SIGN = 'qa'
& $unity -batchmode -quit -projectPath $project -buildTarget Android `
    -executeMethod KM7Build.Android -logFile "$project/Builds/build.log"
if ($LASTEXITCODE -ne 0) { throw "Check $project/Builds/build.log" }
Get-ChildItem "$project/Builds/*.apk"
```

The local build uses your Android debug certificate. Production signing uses external credentials in [V1’s builder](../V1/Tools/KM7Build.cs) and [Discovery’s builder](../Discovery/Assets/Editor/KM7Build.cs). The compiled native libraries are already included. The [hand runtime source](../V1/Tools/HandRuntime) accompanies the V1 snapshot.

## What the tests cover

The archived Unity reports for V1 and Discovery respectively recorded 135 and 62 passes, with zero failures or skips. They describe the original runs. For a device check, record your phone model, Android version, language, input mode and lesson.

1. Deny camera access, select touch and finish a step. Reopen the app and check progress.
2. Test gaze dwell, move off the target and select it again. Verify a single action per dwell.
3. With camera permission, wait for positional tracking, acquire a pinch, release, briefly obscure the view and check recovery. Compare the result with touch.
4. In Discovery, switch languages, rotate the onion specimen, then stop and resume an assisted pour. In V1, compare the three baths and check the correction screen.

[Report a device result](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/issues/new/choose) with a short recording that keeps personal notifications out of view.

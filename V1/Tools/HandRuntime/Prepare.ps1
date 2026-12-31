param([string]$Scratch,[string]$Android,[string]$NativeCache)
$ErrorActionPreference='Stop'
$plugins="$Scratch/Assets/Plugins/Android/arm64-v8a"
New-Item -ItemType Directory $plugins -Force | Out-Null
if($NativeCache){
    # Pinned ARM64 runtime and bridge from the verified 1.22.0 build.
    if((Get-FileHash "$PSScriptRoot/hand.cpp").Hash -ne '54A596319843D734A0EC787593D821E4D2F906A2EF68FA61F2C97A997C5D62BE'){
        throw "Bridge source changed. Rebuild without -NativeCache."
    }
    $expected=@{
        'libneohand.so'='BF81F7C2F39FAE5935E0A1F229D0F700C60EE4E71868DF1E78A8CCB68151EA05'
        'libonnxruntime.so'='999ECFDB5B5A13E4097487773B6D71CE8A075408A237DAAB072E8F5E817BD78E'
    }
    foreach($name in $expected.Keys){
        $src=Join-Path $NativeCache $name
        if((Get-FileHash $src).Hash -ne $expected[$name]){throw "Unexpected native library: $name"}
        Copy-Item $src $plugins -Force
    }
}else{
$ort="$Scratch/Ort"
New-Item -ItemType Directory $ort -Force | Out-Null
Copy-Item "$PSScriptRoot/build.gradle","$PSScriptRoot/settings.gradle" $ort -Force
$java="$Android/OpenJDK/bin/java.exe"
$launcher=(Get-ChildItem "$Android/Tools/gradle/lib/gradle-launcher-*.jar" | Select-Object -First 1).FullName
& $java -classpath $launcher org.gradle.launcher.GradleMain -p $ort prepareRuntime
if($LASTEXITCODE){throw 'ORT preparation failed'}
Copy-Item "$ort/build/jni/arm64-v8a/libonnxruntime.so" $plugins -Force
& "$Android/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang++.exe" --target=aarch64-linux-android26 -std=c++17 -O3 -fPIC -shared -static-libstdc++ -fvisibility=hidden "-I$ort/build/headers" "$PSScriptRoot/hand.cpp" "-L$plugins" -lonnxruntime -llog "-Wl,-z,max-page-size=16384" -o "$plugins/libneohand.so"
if($LASTEXITCODE){throw 'Hand bridge compilation failed'}
}
$models="$Scratch/Assets/Resources/NeoHands"
New-Item -ItemType Directory "$Scratch/Assets/StreamingAssets" -Force | Out-Null
Copy-Item "$PSScriptRoot/LICENSE-ONNXRUNTIME.txt" "$Scratch/Assets/StreamingAssets" -Force
foreach($name in 'hand_detector','hand_landmarks_detector'){ Copy-Item "$models/$name.onnx" "$models/${name}_ort.bytes" -Force }

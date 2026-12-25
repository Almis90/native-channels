#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
out="$PWD/obj/bindings"
root="$(cd ../.. && pwd)"

dotnet run -c Release --project Generator
dotnet run -c Release --project Generator -- --check
dotnet run -c Release --project Verification

case "${1:-managed}" in
    managed) ;;
    swift)
        src="$root/native/apple/Sources"
        swiftc -swift-version 5 -emit-module -emit-library -module-name NativeChannelsNative \
            "$src"/{NativeBridge,MethodChannel}.swift -o "$out/libNativeChannelsNative.dylib"
        swiftc -swift-version 5 -I "$out" -L "$out" -lNativeChannelsNative -Xlinker -rpath -Xlinker "$out" \
            "$out/CurrencyHost.swift" Verification/main.swift -o "$out/check-swift"
        "$out/check-swift"
        ;;
    kotlin)
        src="$root/native/android/library/src/main/java/dev/nativechannels"
        classes="$out/jvm"
        mkdir -p "$classes"
        cp="$classes:${JSON_JAR:?}:${ANDROID_JAR:?}:${ANNOTATIONS_JAR:?}:${KOTLIN_STDLIB:?}"
        javac -cp "$cp" -d "$classes" "$src"/{CancellationHandler,MessageHandler,Reply,RequestContext,RequestHandler}.java
        java -cp "${KOTLIN_LIB:?}/*" org.jetbrains.kotlin.cli.jvm.K2JVMCompiler -no-stdlib -no-reflect \
            -classpath "$cp" -d "$out/check.jar" "$src"/{NativeBridge,MethodChannel}.kt \
            "$src/NativeModule.java" "$out/CurrencyHost.kt" Verification/CurrencyCheck.kt
        javac -cp "$cp:$out/check.jar" -d "$classes" "$src/NativeModule.java"
        java -classpath "$out/check.jar:$cp" dev.nativechannels.contractsample.CurrencyCheckKt
        ;;
    *) echo "Usage: bash verify.sh [managed|swift|kotlin]" >&2; exit 2 ;;
esac

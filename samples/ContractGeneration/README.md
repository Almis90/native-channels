# Generate a currency client and native handlers from C#

This optional experiment takes the wire contract used by the Currency plugin and
generates a .NET client, a Kotlin interface and a Swift protocol. Each native
binding includes its own MethodChannel dispatch. No additional runtime package,
bridge changes or generated files in source control are required.

## Try it

From `samples/ContractGeneration`, run `bash verify.sh` with the repository's
.NET 10 SDK. The script runs the following commands.

```sh
dotnet run -c Release --project Generator
dotnet run -c Release --project Generator -- --check
dotnet run -c Release --project Verification
```

Edit [Contract.cs](Contract.cs) to add another operation, for example
`Task<string> GetDisplayNameAsync(string code, CancellationToken cancellationToken = default);`.
Run the second command alone to detect stale or missing bindings. Regenerate
and implement `onGetDisplayName` in both native test hosts before rerunning
the native checks. Outputs live in `obj/bindings`. The generator reflects on
the compiled sample interface during development. The client uses ordinary
MethodChannel calls and has no reflection dependency on the generator.

```csharp
using var client = new CurrencyClient(channels);
ICurrencyApi currency = client;
var symbol = await currency.GetSymbolAsync("EUR", cancellationToken);
```

Here `channels` is the host's IChannelService. The client owns its channel
handle. The native module installs its CurrencyHost with `install(bridge)`
once per bridge. Check the registration result on Swift. The bridge retains
the handler until teardown. Keep the implementation independent of the bridge
to avoid a reference cycle. Register only one handler for this endpoint.

## What the checks exercise

- The managed check uses InMemoryTransport and an independently written handler
  for `plugin.maui.currency` and `getSymbol`. It verifies the wire names, UTF-8
  result, native error code, unexpected null, caller cancellation and disposal.
- On macOS with Xcode installed, `bash verify.sh swift` builds NativeBridge and
  MethodChannel from source and runs the generated handler through sendRequest.
- For a JVM check on macOS or Linux, use JDK 17. Set `KOTLIN_LIB` to the folder
  containing the Kotlin 2.3 compiler and dependencies (for example Gradle 9.4.1
  lib), `KOTLIN_STDLIB` to its kotlin-stdlib jar, `ANDROID_JAR` to the
  API 36 android.jar, `JSON_JAR` to org.json:json:20180813 and `ANNOTATIONS_JAR`
  to org.jetbrains:annotations:24.0.1 (absolute jar paths). Run
  `bash verify.sh kotlin`. The JVM JSON library precedes Android's stub classes.
  This check uses the background handler and requires no Android Looper.

Each native check sends a real encoded request to its own bridge. These are
separate process-local checks. They do not exercise JNI, Apple bindings,
device deployment or a complete UI host.

## Scope

Only ICurrencyApi is read. Use a lowercase ASCII channel name beginning with
a letter, followed by letters, digits, dots or underscores (256 bytes maximum).
Use PascalCase ASCII operation names ending in Async. The wire name drops
Async and lowercases the first letter. Native handler names use the on prefix.
Each method takes one non-null string and a CancellationToken and returns
Task of non-null string. The token is forwarded to the managed call. The
native examples perform immediate lookups and cannot interrupt work already
running. Throw ChannelError to report a domain error. Unknown methods use the
existing not-implemented response.

The sample deliberately leaves validation of currency codes and locale behavior
to the plugin. It does not handle DTOs, overloads, streams, views, ABI versioning
or general source generation. The existing Currency plugin remains unchanged.

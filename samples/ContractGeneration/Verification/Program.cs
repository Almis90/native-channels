using ContractSample;
using NativeChannels;

var pair = InMemoryTransport.CreatePair();
await using var app = new ChannelService(new BinaryMessenger(pair.Managed));
await using var host = new ChannelService(new BinaryMessenger(pair.Native));
using var endpoint = host.GetMethodChannel("plugin.maui.currency");
using var registration = endpoint.SetMethodCallHandler(Handle);
using var client = new CurrencyClient(app);
ICurrencyApi api = client;
if (await api.GetSymbolAsync("EUR") != "€")
{
    throw new InvalidOperationException("Unexpected currency result.");
}

await Expect<ChannelSerializationException>(() => api.GetSymbolAsync("NULL"));
await Expect<ChannelException>(() => api.GetSymbolAsync("BAD"), error => error.Code == "invalid_currency_code");
using var cancelled = new CancellationTokenSource();
cancelled.Cancel();
await Expect<OperationCanceledException>(() => api.GetSymbolAsync("EUR", cancelled.Token));
client.Dispose();
await Expect<ObjectDisposedException>(() => api.GetSymbolAsync("EUR"));
Console.WriteLine("PASS generated client, error mapping, null result, cancellation and disposal");

static ValueTask<object?> Handle(MethodCall call, CancellationToken cancellationToken)
{
    cancellationToken.ThrowIfCancellationRequested();
    if (call.Method != "getSymbol")
    {
        throw new MethodNotImplementedException(call.Method);
    }

    var code = call.GetArguments<string>();
    return ValueTask.FromResult<object?>(
        code switch
        {
            "EUR" => "€",
            "NULL" => null,
            _ => throw new ChannelException("invalid_currency_code", "Unknown currency"),
        }
    );
}

static async Task Expect<T>(Func<Task> action, Func<T, bool>? matches = null)
    where T : Exception
{
    try
    {
        await action();
    }
    catch (T error) when (matches == null || matches(error))
    {
        return;
    }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

namespace ContractSample;

public interface ICurrencyApi
{
    const string Channel = "plugin.maui.currency";

    Task<string> GetSymbolAsync(string code, CancellationToken cancellationToken = default);
}

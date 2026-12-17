namespace Kjac.SearchProvider.Typesense.Services;

internal interface ITypesenseIndexManager
{
    Task EnsureAsync(string indexAlias, CancellationToken cancellationToken);

    Task ResetAsync(string indexAlias, CancellationToken cancellationToken);
}

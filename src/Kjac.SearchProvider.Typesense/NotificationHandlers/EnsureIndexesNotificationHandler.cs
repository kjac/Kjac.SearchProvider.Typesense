using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Kjac.SearchProvider.Typesense.Services;
using Umbraco.Cms.Core.Search;
using Umbraco.Cms.Core.Search.Configuration;

namespace Kjac.SearchProvider.Typesense.NotificationHandlers;

internal sealed class EnsureIndexesNotificationHandler
    : INotificationAsyncHandler<UmbracoApplicationStartingNotification>
{
    private readonly ITypesenseIndexManager _indexManager;
    private readonly IServiceProvider _serviceProvider;
    private readonly IndexOptions _indexOptions;

    public EnsureIndexesNotificationHandler(
        ITypesenseIndexManager indexManager,
        IServiceProvider serviceProvider,
        IOptions<IndexOptions> indexOptions)
    {
        _indexManager = indexManager;
        _serviceProvider = serviceProvider;
        _indexOptions = indexOptions.Value;
    }

    public async Task HandleAsync(
        UmbracoApplicationStartingNotification notification,
        CancellationToken cancellationToken)
    {
        Type implicitIndexServiceType = typeof(IIndexer);
        Type defaultIndexServiceType = _serviceProvider.GetRequiredService<IIndexer>().GetType();
        Type typesenseIndexerServiceType = typeof(ITypesenseIndexer);

        foreach (ContentIndexRegistration indexRegistration in _indexOptions.GetContentIndexRegistrations())
        {
            var shouldEnsureIndex = indexRegistration.Indexer == typesenseIndexerServiceType
                                    || (indexRegistration.Indexer == implicitIndexServiceType &&
                                        defaultIndexServiceType == typesenseIndexerServiceType);

            if (shouldEnsureIndex)
            {
                await _indexManager.EnsureAsync(indexRegistration.IndexAlias, cancellationToken);
            }
        }
    }
}

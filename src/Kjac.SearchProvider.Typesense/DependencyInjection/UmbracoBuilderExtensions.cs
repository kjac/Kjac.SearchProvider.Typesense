using Kjac.SearchProvider.Typesense.Extensions;
using Kjac.SearchProvider.Typesense.NotificationHandlers;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Search.Configuration;
using Umbraco.Cms.Core.Search.Indexing;
using CoreConstants = Umbraco.Cms.Core.Constants;

namespace Kjac.SearchProvider.Typesense.DependencyInjection;

public static class UmbracoBuilderExtensions
{
    public static IUmbracoBuilder AddTypesenseSearchProvider(this IUmbracoBuilder builder)
    {
        builder.Services.AddTypesense(builder.Config);

        builder.Services.Configure<IndexOptions>(
            options =>
            {
                // register Typesense indexes for draft and published content
                options.RegisterTypesenseContentIndex<IDraftContentChangeStrategy>(
                    CoreConstants.Search.IndexAliases.DraftContent,
                    UmbracoObjectTypes.Document
                );
                options.RegisterTypesenseContentIndex<IPublishedContentChangeStrategy>(
                    CoreConstants.Search.IndexAliases.PublishedContent,
                    UmbracoObjectTypes.Document
                );

                // register Typesense index for media
                options.RegisterTypesenseContentIndex<IDraftContentChangeStrategy>(
                    CoreConstants.Search.IndexAliases.DraftMedia,
                    UmbracoObjectTypes.Media
                );

                // register Typesense index for members
                options.RegisterTypesenseContentIndex<IDraftContentChangeStrategy>(
                    CoreConstants.Search.IndexAliases.DraftMembers,
                    UmbracoObjectTypes.Member
                );
            }
        );

        // ensure all indexes exist before Umbraco has finished start-up
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartingNotification, EnsureIndexesNotificationHandler>();

        return builder;
    }
}

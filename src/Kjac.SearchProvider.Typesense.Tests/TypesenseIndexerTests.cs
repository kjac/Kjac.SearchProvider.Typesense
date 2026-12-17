using Kjac.SearchProvider.Typesense.Services;
using Typesense;
using Umbraco.Cms.Core.Extensions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Search.Indexing;
using Umbraco.Cms.Core.Search.Querying;
using Umbraco.Cms.Core.Search.Querying.Faceting;
using Umbraco.Cms.Core.Search.Querying.Filtering;
using Umbraco.Cms.Core.Search.Querying.Sorting;

namespace Kjac.SearchProvider.Typesense.Tests;

public class TypesenseIndexerTests : TypesenseTestBase
{
    private const string IndexAlias = "someindex";

    protected override async Task PerformOneTimeSetUpAsync()
        => await DeleteIndex(IndexAlias);

    protected override async Task PerformOneTimeTearDownAsync()
        => await DeleteIndex(IndexAlias);

    [Test]
    public async Task CanCreateAndResetIndex()
    {
        await IndexManager.EnsureAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
        Dictionary<string, Guid> ids = await CreateIndexStructure();

        SearchResult result = await SearchAsync(
            filters: [
                new KeywordFilter(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    [ids.First().Value.AsKeyword()],
                    false
                )
            ]
        );
        Assert.That(result.Total, Is.Not.Zero);

        ITypesenseClient client = GetRequiredService<ITypesenseClient>();

        CollectionResponse collectionResponse = await client.RetrieveCollection(IndexAlias);
        Assert.That(collectionResponse.Name, Is.EqualTo(IndexAlias));

        await Indexer.ResetAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);

        collectionResponse = await client.RetrieveCollection(IndexAlias);
        Assert.That(collectionResponse.Name, Is.EqualTo(IndexAlias));

        result = await SearchAsync(
            filters: [
                new KeywordFilter(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    [ids.First().Value.AsKeyword()],
                    false
                )
            ]
        );
        Assert.That(result.Total, Is.Zero);
    }

    [Test]
    public async Task CanDeleteRootDocuments()
    {
        await IndexManager.EnsureAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);

        Dictionary<string, Guid> ids = await CreateIndexStructure();

        await Indexer.DeleteAsync(IndexAlias, [ids["0:root"], ids["2:root"]], TestContext.CurrentContext.CancellationToken);

        for (var i = 0; i < 3; i++)
        {
            SearchResult result = await SearchAsync(
                filters: [
                    new KeywordFilter(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        [ids[$"{i}:root"].AsKeyword()],
                        false
                    )
                ]
            );

            Assert.That(result.Total, Is.EqualTo(i == 1 ? 3 : 0));
        }

        await Indexer.ResetAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
    }

    [Test]
    public async Task CanDeleteDescendantDocuments()
    {
        await IndexManager.EnsureAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);

        Dictionary<string, Guid> ids = await CreateIndexStructure();

        await Indexer.DeleteAsync(IndexAlias, [ids["1:child"], ids["2:grandchild"]], TestContext.CurrentContext.CancellationToken);

        for (var i = 0; i < 3; i++)
        {
            SearchResult result = await SearchAsync(
                filters: [
                    new KeywordFilter(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        [ids[$"{i}:root"].AsKeyword()],
                        false
                    )
                ]
            );

            Assert.That(
                result.Total,
                Is.EqualTo(
                    i switch
                    {
                        0 => 3, // all documents should still be there
                        1 => 1, // child and grandchild should be deleted
                        2 => 2  // grandchild should be deleted
                    }
                )
            );
        }

        await Indexer.ResetAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
    }

    [Test]
    public async Task CanGetIndexMetadata()
    {
        await IndexManager.EnsureAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
        Dictionary<string, Guid> ids = await CreateIndexStructure();

        IndexMetadata metadata = await Indexer.GetMetadataAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
        Assert.Multiple(() =>
        {
            Assert.That(metadata.DocumentCount, Is.EqualTo(ids.Count));
            Assert.That(metadata.HealthStatus, Is.EqualTo(HealthStatus.Healthy));
        });

        await Indexer.ResetAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);

        metadata = await Indexer.GetMetadataAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
        Assert.Multiple(() =>
        {
            Assert.That(metadata.DocumentCount, Is.Zero);
            Assert.That(metadata.HealthStatus, Is.EqualTo(HealthStatus.Empty));
        });
    }

    [Test]
    public async Task CanAddVariant()
    {
        await IndexManager.EnsureAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);

        var id = Guid.NewGuid();
        await Indexer.AddOrUpdateAsync(
            IndexAlias,
            id,
            UmbracoObjectTypes.Unknown,
            [new Variation(Culture: "en-US", Segment: null)],
            [
                new IndexField(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    new IndexValue { Keywords = [id.AsKeyword()] },
                    Culture: null,
                    Segment: null
                )
            ],
            null,
            TestContext.CurrentContext.CancellationToken
        );

        SearchResult result = await SearchAsync(
            culture: "en-US",
            filters: [
                new KeywordFilter(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    [id.AsKeyword()],
                    false
                )
            ]
        );

        Assert.That(result.Total, Is.EqualTo(1));

        await Indexer.AddOrUpdateAsync(
            IndexAlias,
            id,
            UmbracoObjectTypes.Unknown,
            [
                new Variation(Culture: "en-US", Segment: null),
                new Variation(Culture: "da-DK", Segment: null)
            ],
            [
                new IndexField(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    new IndexValue { Keywords = [id.AsKeyword()] },
                    Culture: null,
                    Segment: null
                )
            ],
            null,
            TestContext.CurrentContext.CancellationToken
        );

        foreach (var culture in new [] { "en-US", "da-DK" })
        {
            result = await SearchAsync(
                culture: culture,
                filters: [
                    new KeywordFilter(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        [id.AsKeyword()],
                        false
                    )
                ]
            );

            Assert.That(result.Total, Is.EqualTo(1));
        }

        await Indexer.ResetAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
    }

    [Test]
    public async Task CanRemoveVariant()
    {
        await IndexManager.EnsureAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);

        var id = Guid.NewGuid();
        await Indexer.AddOrUpdateAsync(
            IndexAlias,
            id,
            UmbracoObjectTypes.Unknown,
            [
                new Variation(Culture: "en-US", Segment: null),
                new Variation(Culture: "da-DK", Segment: null)
            ],
            [
                new IndexField(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    new IndexValue { Keywords = [id.AsKeyword()] },
                    Culture: null,
                    Segment: null
                )
            ],
            null,
            TestContext.CurrentContext.CancellationToken
        );

        foreach (var culture in new [] { "en-US", "da-DK" })
        {
            SearchResult result = await SearchAsync(
                culture: culture,
                filters: [
                    new KeywordFilter(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        [id.AsKeyword()],
                        false
                    )
                ]
            );

            Assert.That(result.Total, Is.EqualTo(1));
        }

        await Indexer.AddOrUpdateAsync(
            IndexAlias,
            id,
            UmbracoObjectTypes.Unknown,
            [new Variation(Culture: "en-US", Segment: null)],
            [
                new IndexField(
                    Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                    new IndexValue { Keywords = [id.AsKeyword()] },
                    Culture: null,
                    Segment: null
                )
            ],
            null,
            TestContext.CurrentContext.CancellationToken
        );

        foreach (var culture in new [] { "en-US", "da-DK" })
        {
            SearchResult result = await SearchAsync(
                culture: culture,
                filters: [
                    new KeywordFilter(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        [id.AsKeyword()],
                        false
                    )
                ]
            );

            Assert.That(result.Total, Is.EqualTo(culture == "da-DK" ? 0 : 1));
        }

        await Indexer.ResetAsync(IndexAlias, TestContext.CurrentContext.CancellationToken);
    }

    private async Task<Dictionary<string, Guid>> CreateIndexStructure()
    {
        var ids = new Dictionary<string, Guid>();
        for (var i = 0; i < 3; i++)
        {
            var rootId = Guid.NewGuid();
            var childId = Guid.NewGuid();
            var grandchildId = Guid.NewGuid();
            ids.Add($"{i}:root", rootId);
            ids.Add($"{i}:child", childId);
            ids.Add($"{i}:grandchild", grandchildId);

            await Indexer.AddOrUpdateAsync(
                IndexAlias,
                rootId,
                UmbracoObjectTypes.Unknown,
                [new Variation(Culture: null, Segment: null)],
                [
                    new IndexField(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        new IndexValue { Keywords = [rootId.AsKeyword()] },
                        Culture: null,
                        Segment: null
                    )
                ],
                null,
                TestContext.CurrentContext.CancellationToken
            );

            await Indexer.AddOrUpdateAsync(
                IndexAlias,
                childId,
                UmbracoObjectTypes.Unknown,
                [new Variation(Culture: null, Segment: null)],
                [
                    new IndexField(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        new IndexValue { Keywords = [rootId.AsKeyword(), childId.AsKeyword()] },
                        Culture: null,
                        Segment: null
                    )
                ],
                null,
                TestContext.CurrentContext.CancellationToken
            );

            await Indexer.AddOrUpdateAsync(
                IndexAlias,
                grandchildId,
                UmbracoObjectTypes.Unknown,
                [new Variation(Culture: null, Segment: null)],
                [
                    new IndexField(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        new IndexValue { Keywords = [rootId.AsKeyword(), childId.AsKeyword(), grandchildId.AsKeyword()] },
                        Culture: null,
                        Segment: null
                    )
                ],
                null,
                TestContext.CurrentContext.CancellationToken
            );
        }

        for (var i = 0; i < 3; i++)
        {
            SearchResult result = await SearchAsync(
                filters: [
                    new KeywordFilter(
                        Umbraco.Cms.Core.Constants.Search.FieldNames.PathIds,
                        [ids[$"{i}:root"].AsKeyword()],
                        false
                    )
                ]
            );

            Assert.That(result.Total, Is.EqualTo(3));
        }

        return ids;
    }

    private ITypesenseIndexManager IndexManager => GetRequiredService<ITypesenseIndexManager>();

    private ITypesenseIndexer Indexer => GetRequiredService<ITypesenseIndexer>();

    private ITypesenseSearcher Searcher => GetRequiredService<ITypesenseSearcher>();

    private async Task<SearchResult> SearchAsync(
        string? query = null,
        IEnumerable<Filter>? filters = null,
        IEnumerable<Facet>? facets = null,
        IEnumerable<Sorter>? sorters = null,
        string? culture = null,
        string? segment = null,
        AccessContext? accessContext = null,
        int skip = 0,
        int take = 100)
    {
        SearchResult result = await Searcher.SearchAsync(
            IndexAlias,
            query,
            filters,
            facets,
            sorters,
            culture,
            segment,
            accessContext,
            skip,
            take
        );

        Assert.That(result, Is.Not.Null);
        return result;
    }
}

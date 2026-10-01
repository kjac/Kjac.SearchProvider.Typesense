using Umbraco.Cms.Core.Search.Querying.Filtering;

namespace Kjac.SearchProvider.Typesense.Models.Searching;

internal record SystemFieldFilter(string FieldName, string[] Values, bool Negate) : Filter(FieldName, Negate)
{
}

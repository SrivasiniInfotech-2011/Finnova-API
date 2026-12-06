using MediatR;
using Finnova.Models.Contracts.Lookups;

namespace Finnova.Service.Lookup.Queries.GetLookupDropdownItems;

/// <summary>
/// Returns active dropdown items (Id, Code + display label) for a Module + Lookup Type
/// scope, for consumption by other modules' dropdowns (R6).
/// </summary>
public record GetLookupDropdownItemsQuery(string Module, string LookupType)
    : IRequest<List<LookupDropdownItemResponse>>;

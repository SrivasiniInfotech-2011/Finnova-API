namespace Finnova.Models.Contracts.Lookups;

// Consuming-module projection for dropdowns. The stable ID is included for consumers
// whose domain contracts store lookup foreign keys.
public record LookupDropdownItemResponse(
    Guid Id,
    string Code,
    string Label
);

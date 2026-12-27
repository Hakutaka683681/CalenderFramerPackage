using CalenderFramer.Core.Constants;

namespace CalenderFramer.Application.Abstractions;

public sealed record UserTemplateRecord(
    string Id,
    int SchemaVersion,
    string Name,
    DateTimeOffset CreatedAtUtc,
    CalendarTemplateData Data);

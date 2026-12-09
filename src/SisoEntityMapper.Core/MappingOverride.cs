namespace SisoEntityMapper.Core;

/// <summary>The user's explicit choice of entity for a (SISO type, system) cell on the SISO Mapping sheet.</summary>
public sealed record MappingOverride(SisoEntityType Code, long SystemId, long EntityId);

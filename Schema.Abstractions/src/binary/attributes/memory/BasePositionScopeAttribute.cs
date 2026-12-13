using System;


namespace schema.binary.attributes;

/// <summary>
///   Pushes a local base position scope when entering the annotated class or struct so nested positions and pointers are measured relative to the container start.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public class BasePositionScopeAttribute : Attribute { }


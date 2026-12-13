using System;


namespace schema.autoInterface;

/// <summary>
///   Generates an interface declaring all public members of the annotated class or struct.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public class GenerateInterfaceAttribute : Attribute;


using System;


namespace schema.binary.attributes;

/// <summary>
///   Marks a method to run during reading at its declaration order within the container.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class RLogicAttribute : Attribute { }
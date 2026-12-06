using System;


namespace schema.autoInterface;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public class GenerateInterfaceAttribute : Attribute;


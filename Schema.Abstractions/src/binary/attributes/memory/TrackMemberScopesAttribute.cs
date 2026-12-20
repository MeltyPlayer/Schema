using System;

namespace schema.binary.attributes;

/// <summary>
///   Opts a container type into emitting write-time member scope tracking
///   so external assemblies can target nested members via dot-separated paths
///   such as <c>[WPointerTo("Child.Member")]</c> or <c>[WSizeOfMember("Child.Member")]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class TrackMemberScopesAttribute : Attribute;


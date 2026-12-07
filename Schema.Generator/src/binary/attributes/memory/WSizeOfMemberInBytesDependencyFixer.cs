using System.Collections.Generic;
using System.Linq;

namespace schema.binary.attributes;

public class WSizeOfMemberInBytesDependencyFixer {
  public void CollectDependencies(
      Dictionary<string, HashSet<string>> trackedMembersByContainerKey,
      IChain<IAccessChainNode> accessChain) {
    foreach (var typeChainNode in accessChain.RootToTarget.Skip(1)) {
      if (!trackedMembersByContainerKey.TryGetValue(
              typeChainNode.ContainerTypeKey,
              out var memberNames)) {
        memberNames = [];
        trackedMembersByContainerKey[typeChainNode.ContainerTypeKey] =
            memberNames;
      }

      memberNames.Add(typeChainNode.MemberName);
    }
  }
}
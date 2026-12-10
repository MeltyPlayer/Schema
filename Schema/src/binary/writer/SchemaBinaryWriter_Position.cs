using System.Runtime.CompilerServices;
using System.Threading.Tasks;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetPointerToMemberRelativeToScope(string memberPath)
    => this.context_.GetPointerToMemberRelativeToScope(memberPath, 0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetPointerToMemberRelativeToScope(
      string memberPath,
      int parentScopeHops)
    => this.context_.GetPointerToMemberRelativeToScope(
        memberPath,
        parentScopeHops);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetSizeOfMemberRelativeToScope(string memberPath)
    => this.context_.GetSizeOfMemberRelativeToScope(memberPath, 0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetSizeOfMemberRelativeToScope(
      string memberPath,
      int parentScopeHops)
    => this.context_.GetSizeOfMemberRelativeToScope(
        memberPath,
        parentScopeHops);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfMember(string memberName)
    => this.context_.MarkStartOfMember(memberName, this.GetLocalPosition());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfMember()
    => this.context_.MarkEndOfMember(this.GetLocalPosition());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberScope() => this.context_.PushMemberScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopMemberScope() => this.context_.PopMemberScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushLocalSpace()
    => this.context_.PushLocalSpace(this.impl_.GetAbsolutePosition());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopLocalSpace() => this.context_.PopLocalSpace();
}
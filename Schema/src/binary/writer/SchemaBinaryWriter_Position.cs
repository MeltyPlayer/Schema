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
  public Task<long> GetPointerRelativeToMember(
      string targetMemberPath,
      string baseMemberPath)
    => this.context_.GetPointerRelativeToMember(
        targetMemberPath,
        baseMemberPath,
        0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetPointerRelativeToMember(
      string targetMemberPath,
      string baseMemberPath,
      int parentScopeHops)
    => this.context_.GetPointerRelativeToMember(
        targetMemberPath,
        baseMemberPath,
        parentScopeHops);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetPointerToMemberRelativeToSection(
      string targetMemberPath,
      string sectionName)
    => this.context_.GetPointerToMemberRelativeToSection(
        targetMemberPath,
        sectionName,
        0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetPointerToMemberRelativeToSection(
      string targetMemberPath,
      string sectionName,
      int parentScopeHops)
    => this.context_.GetPointerToMemberRelativeToSection(
        targetMemberPath,
        sectionName,
        parentScopeHops);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetRelativePointer(
      Task<long> targetPositionTask,
      Task<long> basePositionTask)
    => WriteContext.GetRelativePointer(targetPositionTask, basePositionTask);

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
  public bool TryBeginSharedWrite(
      object instance,
      out Task<long> absoluteStartPosition,
      out Task<long> absoluteEndPosition)
    => this.context_.TryBeginSharedWrite(
        instance,
        out absoluteStartPosition,
        out absoluteEndPosition);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteSharedWrite(
      object instance,
      Task<long> absoluteStartPosition,
      Task<long> absoluteEndPosition)
    => this.context_.CompleteSharedWrite(
        instance,
        absoluteStartPosition,
        absoluteEndPosition);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkSharedMember(
      string memberName,
      Task<long> absoluteStartPosition,
      Task<long> absoluteEndPosition)
    => this.context_.MarkSharedMember(
        memberName,
        this.context_.GetLocalPosition(absoluteStartPosition),
        this.context_.GetLocalPosition(absoluteEndPosition));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushPositionScope()
    => this.context_.PushPositionScope(this.impl_.GetAbsolutePosition());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopPositionScope() => this.context_.PopPositionScope();
}
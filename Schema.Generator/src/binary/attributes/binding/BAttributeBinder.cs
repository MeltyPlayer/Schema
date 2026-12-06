using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.types;


namespace schema.binary.attributes;

internal interface IAttributeBinder {
  Type AttributeType { get; }
  object? Bind(Attribute attribute, MemberReferenceResolver resolver);
}

internal abstract class BAttributeBinder<TAttribute> : IAttributeBinder
    where TAttribute : Attribute {
  public Type AttributeType => typeof(TAttribute);

  public object? Bind(Attribute attribute, MemberReferenceResolver resolver)
    => this.Bind((TAttribute) attribute, resolver);

  protected abstract object? Bind(TAttribute attribute,
                                  MemberReferenceResolver resolver);
}

internal static class AttributeBinderManager {
  private static readonly IReadOnlyDictionary<Type, IAttributeBinder>
      BINDERS_BY_TYPE_ =
          IAttributeBinder
              .AllImplementations()
              .Select(t => (IAttributeBinder) t.GetConstructor([])!.Invoke([]))
              .ToDictionary(b => b.AttributeType);

  public static object? Bind(Attribute attribute,
                             Func<MemberReferenceResolver> getResolver)
    => BINDERS_BY_TYPE_.TryGetValue(attribute.GetType(), out var binder)
        ? binder.Bind(attribute, getResolver())
        : null;
}


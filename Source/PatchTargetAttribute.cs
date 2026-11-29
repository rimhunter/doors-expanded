using System;

namespace DoorsExpanded
{
    public enum PatchKind
    {
        Prefix,
        Postfix,
        Transpiler,
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class PatchTargetAttribute : Attribute
    {
        public PatchTargetAttribute(Type type, string method, PatchKind kind)
        {
            Type = type;
            Method = method;
            Kind = kind;
        }

        public Type Type { get; }
        public string Method { get; }
        public PatchKind Kind { get; }
    }
}

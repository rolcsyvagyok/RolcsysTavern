// Minimal stand-ins for the JetBrains.Annotations attributes UnitySpy's source uses (they only document intent).
namespace JetBrains.Annotations
{
    using System;

    [AttributeUsage(AttributeTargets.All)]
    internal sealed class NotNullAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.All)]
    internal sealed class PublicAPIAttribute : Attribute
    {
    }
}

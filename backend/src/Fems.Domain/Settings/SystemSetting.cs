using Fems.Domain.Common;

namespace Fems.Domain.Settings;

public enum SettingValueType
{
    Text,
    Number,
    Boolean,
}

/// <summary>A value the admin can change without new code, such as the VAT rate.</summary>
public sealed class SystemSetting : Entity
{
    public required string Key { get; init; }

    /// <summary>Null means "not set yet": some settings have no default on purpose (decision Q2).</summary>
    public string? Value { get; set; }

    public required SettingValueType ValueType { get; init; }
}

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Fems.Domain.Settings;

namespace Fems.Application.Settings;

/// <summary>A setting the program knows. The limits only stop typing mistakes; they are not company policy.</summary>
/// <param name="StartValue">Null when management has to decide first (decision Q2).</param>
/// <param name="Required">False when the setting may stay empty.</param>
public sealed record SettingDefinition(
    string Key, SettingValueType ValueType, string? StartValue, bool Required, decimal Min = 0, decimal Max = 0, int Decimals = 0)
{
    /// <summary>The value as it is stored, or null when it is not allowed.</summary>
    public string? Normalize(string value)
    {
        if (ValueType == SettingValueType.Boolean) return value is "true" or "false" ? value : null;
        return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            && number >= Min && number <= Max && decimal.Round(number, Decimals) == number
                ? number.ToString("0.##", CultureInfo.InvariantCulture)
                : null;
    }
}

public static class SettingKeys
{
    public const string VatRate = "Vat.Rate";
    public const string AdvanceMaxAmount = "Advance.MaxAmount";
    public const string AdvanceSettlementDays = "Advance.SettlementDays";
    public const string AdvanceRestrictWhenOverdue = "Advance.RestrictWhenOverdue";
    public const string SeparatePayerFromApprover = "Approval.SeparatePayerFromApprover";

    public const string FilesMaxSizeMb = "Files.MaxSizeMb";

    /// <summary>In the order of the screen.</summary>
    public static IReadOnlyList<SettingDefinition> All { get; } =
    [
        new(VatRate, SettingValueType.Number, "15", Required: true, Min: 0, Max: 100, Decimals: 2), // Q4
        new(AdvanceMaxAmount, SettingValueType.Number, null, Required: false, Min: 0.01m, Max: 9_999_999.99m, Decimals: 2), // Q2
        new(AdvanceSettlementDays, SettingValueType.Number, null, Required: false, Min: 1, Max: 365), // Q2
        new(AdvanceRestrictWhenOverdue, SettingValueType.Boolean, "false", Required: true), // Q2
        new(SeparatePayerFromApprover, SettingValueType.Boolean, "true", Required: true), // Q15
        // Chosen by Iqra (task 2.1). Above 25 the web server itself refuses the upload.
        new(FilesMaxSizeMb, SettingValueType.Number, "20", Required: true, Min: 1, Max: 25),
    ];
}

/// <param name="Value">Text for every type: "15", "2500.5", "true". Empty means "not set".</param>
public sealed record SettingInput([MaxLength(500)] string? Value, byte[]? RowVersion);

public sealed record SettingView(
    string Key, SettingValueType ValueType, string? Value, bool Required, decimal Min, decimal Max, int Decimals,
    byte[] RowVersion);

public interface ISettingsService
{
    Task<IReadOnlyList<SettingView>> ListAsync(CancellationToken cancellationToken);

    Task<SettingView> ChangeAsync(string key, SettingInput input, CancellationToken cancellationToken);
}

using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Settings;
using Fems.Domain.Settings;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Settings;

/// <summary>Settings hold for the whole company, so they need an admin with the scope All.</summary>
public sealed class SettingsService(FemsDbContext db, IAccessService access) : ISettingsService
{
    public async Task<IReadOnlyList<SettingView>> ListAsync(CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        var saved = await db.Set<SystemSetting>().AsNoTracking().ToDictionaryAsync(s => s.Key, cancellationToken);
        return [.. SettingKeys.All.Where(d => saved.ContainsKey(d.Key)).Select(d => ToView(d, saved[d.Key]))];
    }

    public async Task<SettingView> ChangeAsync(string key, SettingInput input, CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        var definition = SettingKeys.All.SingleOrDefault(d => d.Key == key) ?? throw new NotFoundException();
        var setting = await db.Set<SystemSetting>().SingleOrDefaultAsync(s => s.Key == key, cancellationToken)
            ?? throw new NotFoundException();
        db.Entry(setting).Property(s => s.RowVersion).OriginalValue =
            input.RowVersion ?? throw new RuleException(RuleCodes.ChangedBySomeoneElse);

        var text = Text.Clean(input.Value);
        var value = text is null ? null : definition.Normalize(text);
        if (value is null && (text is not null || definition.Required))
        {
            throw new RuleException(RuleCodes.InvalidSetting, "value");
        }

        setting.Value = value;
        await db.SaveOrExplainAsync(cancellationToken);
        return ToView(definition, setting);
    }

    private static SettingView ToView(SettingDefinition definition, SystemSetting setting) => new(
        definition.Key, definition.ValueType, setting.Value, definition.Required, definition.Min, definition.Max,
        definition.Decimals, setting.RowVersion);

    private async Task CheckAccessAsync(CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.AdminSettingsManage], cancellationToken);
        if (scope is not { All: true }) throw new AccessDeniedException();
    }
}

public static class SettingsExtensions
{
    public static IServiceCollection AddFemsSettings(this IServiceCollection services) =>
        services.AddScoped<ISettingsService, SettingsService>();
}

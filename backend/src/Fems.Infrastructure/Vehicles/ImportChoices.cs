using Fems.Application.Vehicles;

namespace Fems.Infrastructure.Vehicles;

/// <summary>A company, vehicle type, branch or department that a row of the file names.</summary>
internal sealed class ImportChoice(string name, long id, bool isActive = true)
{
    public string Name => name;

    /// <summary>0 until it is saved.</summary>
    public long Id { get; set; } = id;

    public bool IsActive => isActive;

    public string Code { get; init; } = "";

    /// <summary>Only for a department. Null when it works for all branches.</summary>
    public ImportChoice? Branch { get; init; }
}

/// <summary>What the system has, and what the sheet Lists adds to it when a row uses it.</summary>
internal sealed class ImportChoices(IEnumerable<(string Name, ImportChoice Choice)> known, Func<string, ImportChoice?> add)
{
    private readonly ILookup<string, ImportChoice> _known =
        known.ToLookup(k => k.Name, k => k.Choice, StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, ImportChoice?> _added = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<ImportChoice> Added => _added.Values.OfType<ImportChoice>();

    /// <summary>Null when the cell is empty or names something that cannot be chosen. The row then has an issue.</summary>
    public ImportChoice? Find(ImportRow row, string heading)
    {
        if (row.Needed(heading) is not { } name) return null;

        ImportChoice? found;
        if (_known.Contains(name)) found = _known[name].FirstOrDefault(c => c.IsActive);
        else if (!_added.TryGetValue(name, out found)) _added[name] = found = add(name);

        if (found is null) row.Refuse(heading, ImportProblem.NotInList);
        return found;
    }
}

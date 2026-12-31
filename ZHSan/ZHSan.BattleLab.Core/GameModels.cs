namespace BattleLab;

/// <summary>
/// 兵种（对应 CommonData.dat → MilitaryKinds.json），只保留战斗结算需要的字段。
/// </summary>
public sealed class MilitaryKind
{
    public int Id { get; init; }
    public string Name { get; init; }
    public int Type { get; init; }

    /// <summary>基础攻击（Army.Offence 的基数）</summary>
    public int Offence { get; init; }

    /// <summary>基础防御（Army.Defence 的基数）</summary>
    public int Defence { get; init; }

    public int OffencePerScale { get; init; }
    public int DefencePerScale { get; init; }
    public int OffencePer100Experience { get; init; }
    public int DefencePer100Experience { get; init; }

    /// <summary>一“规模”的兵力（MinScale），兵力不足时攻防按比例缩减</summary>
    public int MinScale { get; init; }

    /// <summary>满编兵力上限</summary>
    public int MaxScale { get; init; }

    /// <summary>旧口径（1.26）伤兵比例，仅用于对照</summary>
    public int InjuryChance { get; init; }

    /// <summary>是否远程（影响防御侧克制的判定分支）</summary>
    public bool ArrowOffence { get; init; }

    /// <summary>攻城伤害系数</summary>
    public float ArchitectureDamageRate { get; init; }

    /// <summary>被城池反击时的承伤系数（1.27 §3.4）</summary>
    public float ArchitectureCounterDamageRate { get; init; }

    /// <summary>器械/工事：1.27 起按 M_结构 承伤（§3.7）</summary>
    public bool IsSiegeEquipment => Type == 4;

    public string TypeName => Type switch
    {
        0 => "步兵",
        1 => "弩兵",
        2 => "骑兵",
        3 => "水军",
        4 => "器械",
        _ => "其他"
    };

    public override string ToString() => $"{Name}（ID {Id}·{TypeName}）";
}

/// <summary>
/// 武将（剧本 Persons.json），只取影响攻防的统帅/武力与状态。
/// </summary>
public sealed class Person
{
    public int Id { get; init; }
    public string SurName { get; init; }
    public string GivenName { get; init; }
    public string CalledName { get; init; }
    public int Strength { get; init; }
    public int Command { get; init; }
    public int Intelligence { get; init; }
    public int Braveness { get; init; }
    public int Calmness { get; init; }
    public bool Alive { get; init; }
    public bool Available { get; init; }

    public string Name
    {
        get
        {
            string full = (SurName ?? string.Empty) + (GivenName ?? string.Empty);
            if (full.Length > 0) return full;
            return string.IsNullOrWhiteSpace(CalledName) ? $"武将{Id}" : CalledName;
        }
    }

    public override string ToString() => $"{Name}（ID {Id}·统{Command}/武{Strength}）";
}

/// <summary>
/// 势力（剧本 Factions.json）。
/// </summary>
public sealed class Faction
{
    public int Id { get; init; }
    public string Name { get; init; }
    public int LeaderId { get; init; }
    public IReadOnlyList<int> ArchitectureIds { get; init; } = Array.Empty<int>();

    /// <summary>该势力可编成的兵种（BaseMilitaryKindsString）</summary>
    public IReadOnlyList<int> MilitaryKindIds { get; init; } = Array.Empty<int>();

    public override string ToString() => $"{Name}（ID {Id}）";
}

/// <summary>
/// 城池（剧本 Architectures.json），这里只用它承载武将名单（PersonsString）。
/// </summary>
public sealed class Architecture
{
    public int Id { get; init; }
    public string Name { get; init; }
    public int StateId { get; init; }
    public IReadOnlyList<int> PersonIds { get; init; } = Array.Empty<int>();
}

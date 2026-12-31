namespace BattleLab;

/// <summary>
/// 从真实数据里组装参战部队：势力 + 武将（可空）+ 兵种 + 兵力/士气/经验。
/// </summary>
public static class BattleSideFactory
{
    public static BattleSide Create(GameDatabase database, int factionId, int personId, int kindId,
        int quantity, int morale = 100, int experience = 0)
    {
        if (database == null) throw new ArgumentNullException(nameof(database));

        Faction faction = factionId >= 0 ? database.FindFaction(factionId) : null;
        Person person = personId >= 0 ? database.FindPerson(personId) : null;
        MilitaryKind kind = database.FindKind(kindId)
            ?? throw new ArgumentException($"不存在 ID={kindId} 的兵种");

        int finalQuantity = quantity > 0 ? quantity : kind.MaxScale;
        return new BattleSide
        {
            FactionName = faction?.Name ?? string.Empty,
            Kind = kind,
            Leader = person,
            InitialQuantity = finalQuantity,
            Quantity = finalQuantity,
            InitialMorale = morale,
            Morale = morale,
            Experience = experience
        };
    }

    /// <summary>
    /// 取该势力的默认部队（君主 + 首个可编成兵种 + 满编兵力），方便“没指定就用它”的场景。
    /// </summary>
    public static int DefaultPersonId(GameDatabase database, int factionId)
        => database.GetFactionPersons(factionId).FirstOrDefault()?.Id ?? -1;

    public static int DefaultKindId(GameDatabase database, int factionId)
        => database.GetFactionKinds(factionId).FirstOrDefault()?.Id ?? 0;
}

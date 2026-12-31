using System.Text.Json;

namespace BattleLab;

/// <summary>
/// 真实数据快照：CommonData.dat（兵种） + 剧本 *.dat（武将/势力/城池）。
/// 只做“读文件 → 建模型 → 建索引”，不做任何战斗计算。
/// </summary>
public sealed class GameDatabase
{
    private readonly Dictionary<int, MilitaryKind> _kindById = new();
    private readonly Dictionary<int, Person> _personById = new();
    private readonly Dictionary<int, Faction> _factionById = new();
    private readonly Dictionary<int, Architecture> _architectureById = new();

    public IReadOnlyList<MilitaryKind> MilitaryKinds { get; private set; } = Array.Empty<MilitaryKind>();
    public IReadOnlyList<Person> Persons { get; private set; } = Array.Empty<Person>();
    public IReadOnlyList<Faction> Factions { get; private set; } = Array.Empty<Faction>();
    public IReadOnlyList<Architecture> Architectures { get; private set; } = Array.Empty<Architecture>();

    public string CommonDataPath { get; private set; } = string.Empty;
    public string ScenarioPath { get; private set; } = string.Empty;

    /// <summary>
    /// 一次载入 CommonData.dat + 剧本 .dat。剧本缺失时只保留兵种数据（可用于纯兵种对比）。
    /// </summary>
    public static GameDatabase Load(string commonDataPath, string scenarioPath = null)
    {
        var database = new GameDatabase { CommonDataPath = commonDataPath, ScenarioPath = scenarioPath };
        database.LoadMilitaryKinds(commonDataPath);
        if (!string.IsNullOrWhiteSpace(scenarioPath)) database.LoadScenario(scenarioPath);
        return database;
    }

    private void LoadMilitaryKinds(string path)
    {
        using JsonDocument document = DatArchive.ReadJson(path, "MilitaryKinds.json");
        var list = new List<MilitaryKind>();
        foreach (JsonElement element in document.RootElement.EnumerateArray())
        {
            var kind = new MilitaryKind
            {
                Id = Json.Int(element, "Id"),
                Name = Json.Str(element, "Name") ?? $"兵种{Json.Int(element, "Id")}",
                Type = Json.Int(element, "Type"),
                Offence = Json.Int(element, "Offence"),
                Defence = Json.Int(element, "Defence"),
                OffencePerScale = Json.Int(element, "OffencePerScale"),
                DefencePerScale = Json.Int(element, "DefencePerScale"),
                OffencePer100Experience = Json.Int(element, "OffencePer100Experience"),
                DefencePer100Experience = Json.Int(element, "DefencePer100Experience"),
                MinScale = Json.Int(element, "MinScale"),
                MaxScale = Json.Int(element, "MaxScale"),
                InjuryChance = Json.Int(element, "InjuryChance"),
                ArrowOffence = Json.Bool(element, "ArrowOffence"),
                ArchitectureDamageRate = Json.Flt(element, "ArchitectureDamageRate"),
                ArchitectureCounterDamageRate = Json.Flt(element, "ArchitectureCounterDamageRate")
            };
            list.Add(kind);
            _kindById[kind.Id] = kind;
        }
        MilitaryKinds = list;
    }

    private void LoadScenario(string path)
    {
        var persons = new List<Person>();
        using (JsonDocument document = DatArchive.ReadJson(path, "Persons.json"))
        {
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                var person = new Person
                {
                    Id = Json.Int(element, "Id"),
                    SurName = Json.Str(element, "SurName"),
                    GivenName = Json.Str(element, "GivenName"),
                    CalledName = Json.Str(element, "CalledName"),
                    Strength = Json.Int(element, "BaseStrength"),
                    Command = Json.Int(element, "BaseCommand"),
                    Intelligence = Json.Int(element, "BaseIntelligence"),
                    Braveness = Json.Int(element, "BaseBraveness"),
                    Calmness = Json.Int(element, "BaseCalmness"),
                    Alive = Json.Bool(element, "Alive", true),
                    Available = Json.Bool(element, "Available", true)
                };
                persons.Add(person);
                _personById[person.Id] = person;
            }
        }
        Persons = persons;

        var architectures = new List<Architecture>();
        using (JsonDocument document = DatArchive.ReadJson(path, "Architectures.json"))
        {
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                var architecture = new Architecture
                {
                    Id = Json.Int(element, "Id"),
                    Name = Json.Str(element, "Name") ?? $"城池{Json.Int(element, "Id")}",
                    StateId = Json.Int(element, "StateId"),
                    PersonIds = Json.IdList(Json.Str(element, "PersonsString"))
                };
                architectures.Add(architecture);
                _architectureById[architecture.Id] = architecture;
            }
        }
        Architectures = architectures;

        var factions = new List<Faction>();
        using (JsonDocument document = DatArchive.ReadJson(path, "Factions.json"))
        {
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                var faction = new Faction
                {
                    Id = Json.Int(element, "Id"),
                    Name = Json.Str(element, "Name") ?? $"势力{Json.Int(element, "Id")}",
                    LeaderId = Json.Int(element, "LeaderID", -1),
                    ArchitectureIds = Json.IdList(Json.Str(element, "ArchitecturesString")),
                    MilitaryKindIds = Json.IdList(Json.Str(element, "BaseMilitaryKindsString"))
                };
                factions.Add(faction);
                _factionById[faction.Id] = faction;
            }
        }
        Factions = factions;
    }

    public MilitaryKind FindKind(int id) => _kindById.TryGetValue(id, out MilitaryKind kind) ? kind : null;

    public Person FindPerson(int id) => _personById.TryGetValue(id, out Person person) ? person : null;

    public Faction FindFaction(int id) => _factionById.TryGetValue(id, out Faction faction) ? faction : null;

    public Architecture FindArchitecture(int id)
        => _architectureById.TryGetValue(id, out Architecture architecture) ? architecture : null;

    /// <summary>
    /// 势力可出战的武将：Faction.ArchitecturesString → Architecture.PersonsString → 武将。
    /// 剧本里没有直接存“势力→武将”，只能走这条链；顺便过滤已死亡/不可用的人。
    /// </summary>
    public IReadOnlyList<Person> GetFactionPersons(int factionId)
    {
        Faction faction = FindFaction(factionId);
        if (faction == null) return Array.Empty<Person>();

        var seen = new HashSet<int>();
        var result = new List<Person>();
        // 君主优先，便于默认选中
        if (faction.LeaderId >= 0 && _personById.TryGetValue(faction.LeaderId, out Person leader) && leader.Alive)
        {
            seen.Add(leader.Id);
            result.Add(leader);
        }
        foreach (int architectureId in faction.ArchitectureIds)
        {
            Architecture architecture = FindArchitecture(architectureId);
            if (architecture == null) continue;
            foreach (int personId in architecture.PersonIds)
            {
                if (!seen.Add(personId)) continue;
                if (!_personById.TryGetValue(personId, out Person person)) continue;
                if (!person.Alive) continue;
                result.Add(person);
            }
        }
        return result;
    }

    /// <summary>
    /// 势力可编成兵种：优先用 Faction.BaseMilitaryKindsString，空则回退全部兵种。
    /// </summary>
    public IReadOnlyList<MilitaryKind> GetFactionKinds(int factionId)
    {
        Faction faction = FindFaction(factionId);
        if (faction == null || faction.MilitaryKindIds.Count == 0) return MilitaryKinds;

        var result = new List<MilitaryKind>();
        foreach (int kindId in faction.MilitaryKindIds)
        {
            MilitaryKind kind = FindKind(kindId);
            if (kind != null) result.Add(kind);
        }
        return result.Count > 0 ? result : MilitaryKinds;
    }

    /// <summary>
    /// 一句话概览，供 CLI/GUI 状态栏使用
    /// </summary>
    public string Describe()
    {
        string scenario = string.IsNullOrWhiteSpace(ScenarioPath)
            ? "未载入剧本"
            : $"{Path.GetFileName(ScenarioPath)}：武将 {Persons.Count}、势力 {Factions.Count}、城池 {Architectures.Count}";
        return $"兵种 {MilitaryKinds.Count}（{Path.GetFileName(CommonDataPath)}）；{scenario}";
    }
}

/// <summary>
/// JSON 字段读取助手：真实数据里有 null、尾逗号、字段缺失，统一走容错读取。
/// </summary>
internal static class Json
{
    public static int Int(JsonElement element, string name, int defaultValue = 0)
    {
        if (!TryGet(element, name, out JsonElement value)) return defaultValue;
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out int number) ? number : (int)value.GetDouble(),
            JsonValueKind.String => int.TryParse(value.GetString(), out int parsed) ? parsed : defaultValue,
            JsonValueKind.True => 1,
            _ => defaultValue
        };
    }

    public static float Flt(JsonElement element, string name, float defaultValue = 0f)
    {
        if (!TryGet(element, name, out JsonElement value)) return defaultValue;
        return value.ValueKind switch
        {
            JsonValueKind.Number => (float)value.GetDouble(),
            JsonValueKind.String => float.TryParse(value.GetString(), out float parsed) ? parsed : defaultValue,
            _ => defaultValue
        };
    }

    public static bool Bool(JsonElement element, string name, bool defaultValue = false)
    {
        if (!TryGet(element, name, out JsonElement value)) return defaultValue;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => value.TryGetInt32(out int number) && number != 0,
            JsonValueKind.String => bool.TryParse(value.GetString(), out bool parsed) && parsed,
            _ => defaultValue
        };
    }

    public static string Str(JsonElement element, string name)
    {
        if (!TryGet(element, name, out JsonElement value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>把 "22 23 24 72 " 这类空格分隔 ID 串解析为整数列表</summary>
    public static IReadOnlyList<int> IdList(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<int>();
        var result = new List<int>();
        foreach (string token in raw.Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(token, out int id)) result.Add(id);
        }
        return result;
    }

    private static bool TryGet(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out value)) return true;
        value = default;
        return false;
    }
}

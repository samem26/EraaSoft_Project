using TrainSystem.Api.Models;

namespace TrainSystem.Api.Data;

internal static class StationNames
{
    // Shared stations in the Cairo–Alexandria seed route and the bundled timetable/fare data.
    private static readonly Dictionary<string, string> ArabicAliases = new(StringComparer.Ordinal)
    {
        ["القاهرة"] = "Cairo",
        ["الزاوية الحمراء"] = "Zawya Hamraa",
        ["شبرا الخيمة"] = "Shubra El-Kheima",
        ["قليوب"] = "Qalyub",
        ["قها"] = "Qaha",
        ["طوخ"] = "Toukh",
        ["سندهور"] = "Sandanhour",
        ["بنها"] = "Banha",
        ["عرب الرمل"] = "Arab Raml",
        ["قويسنا"] = "Quesna",
        ["بركة السبع"] = "Berket El-Sabaa",
        ["أبو مشهور"] = "Abo Mashhour",
        ["طنطا"] = "Tanta",
        ["كفر الزيات"] = "Kafr El-Zayat",
        ["التوفيقية"] = "Tawfiqia",
        ["ايتاي البارود"] = "Itay El-Barud",
        ["دمنهور"] = "Damanhour",
        ["أبو حمص"] = "Abo Hummus",
        ["كفر الدوار"] = "Kafr El-Dawwar",
        ["سيدي جابر"] = "Sidi Gaber",
        ["الحضرة"] = "Hadra",
        ["الإسكندرية"] = "Alexandria"
    };

    private static readonly Dictionary<string, string> ArabicDisplayNames =
        ArabicAliases.ToDictionary(alias => alias.Value, alias => alias.Key, StringComparer.OrdinalIgnoreCase);

    internal static string ArabicDisplayName(string name) =>
        ArabicDisplayNames.GetValueOrDefault(name.Trim(), name);

    internal static string Key(string name)
    {
        string trimmed = name.Trim();
        return ArabicAliases.GetValueOrDefault(trimmed, trimmed);
    }

    internal static Dictionary<string, Station> Index(IEnumerable<Station> stations)
    {
        var byName = new Dictionary<string, Station>(StringComparer.OrdinalIgnoreCase);
        // If both spellings already exist, prefer the canonical name and keep both rows.
        foreach (var station in stations.OrderBy(s => ArabicAliases.ContainsKey(s.Name.Trim())).ThenBy(s => s.Id))
        {
            byName.TryAdd(Key(station.Name), station);
        }

        return byName;
    }
}

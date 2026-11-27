namespace NotepadApp.WinForms.Platform;

// NotepadApp'in dosyalari:
//   %LocalAppData%\NotepadApp\notlar.json       notlar (+ notlar.json.bak onceki surum, notlar.bozuk-*.json)
//   %LocalAppData%\NotepadApp\logs\             log (1 MB x 5)
// Program klasorune veri yazilmaz. Klasorler silinirse ilk kullanimda yeniden olusturulur.
public static class UygulamaYollari
{
    // Testler exe'yi gecici klasorle calistirir; gercek notlara/loglara dokunulmaz.
    public const string TestKlasoruDegiskeni = "NOTEPAD_VERI_KLASORU";

    public static string KokKlasor()
    {
        string? test = Environment.GetEnvironmentVariable(TestKlasoruDegiskeni);
        string klasor = !string.IsNullOrWhiteSpace(test)
            ? test
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NotepadApp");
        Directory.CreateDirectory(klasor);
        return klasor;
    }

    public static string NotDosyasi() => Path.Combine(KokKlasor(), "notlar.json");

    public static string GunlukDosyasi()
    {
        string klasor = Path.Combine(KokKlasor(), "logs");
        Directory.CreateDirectory(klasor);
        return Path.Combine(klasor, "notepadapp.log");
    }
}

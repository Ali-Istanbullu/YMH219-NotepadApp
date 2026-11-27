namespace NotepadApp.Core;

// Tarih kaynagi: testlerde sabit/ilerletilebilir saat verilir.
public interface ISaat
{
    DateTimeOffset Simdi { get; }
}

public sealed class SistemSaati : ISaat
{
    public DateTimeOffset Simdi => DateTimeOffset.Now;
}

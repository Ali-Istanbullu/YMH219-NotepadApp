using NotepadApp.Core;

namespace NotepadApp.UnitTests;

// Elle ilerletilen saat: tarihlerin ne zaman degistigi kesin test edilir.
public sealed class SahteSaat : ISaat
{
    public DateTimeOffset Simdi { get; private set; } = new(2026, 11, 27, 13, 0, 0, TimeSpan.FromHours(3));

    public void Ilerlet(TimeSpan sure) => Simdi += sure;
}

using System.Windows;
using System.Windows.Media;
namespace Dvadtsatka;

/// <summary>What became of a thing that was dropped on a pet: a small card in its light with the picture and the name. It takes nothing from the keyboard, goes by itself into the hand of the pet, and can take the thing back.</summary>
internal sealed class GiftCard : Pane
{
    public const double Wide = 296, High = 58; private readonly string head, name; private readonly Fav? fav; private readonly bool sad; private readonly Pill? undo; private double left = 4.2; /// <summary>Time is up: it flies away.</summary>
    public Action<GiftCard>? Over_; internal Pill? Undo => undo; internal string Head => head; internal string Name_ => name;
    public GiftCard(string head, string name, Fav? fav, bool sad, Action? back, double dpi, bool contrast, bool motion) : base(name.Length > 0 ? head + ": " + name : head, sad ? Glow.Amber : Glow.Ice, dpi, contrast, motion)
    {
        this.head = head; this.name = name; this.fav = fav; this.sad = sad; if (back is not null) undo = Own(new Pill(this, "Убрать", size: 12) { Do = () => { left = 0; back(); Close(); } });
    }
    protected override double Lay(double w) { if (undo is not null) Put(undo, w - 74, 16, 64, 26); return High; }
    protected override bool Alive(double dt) { if (Closing) return false; if (IsMouseOver) { left = Math.Max(left, 1.5); return true; } if (left > 0 && (left -= dt) <= 0) { if (Over_ is not null) Over_(this); else Close(); } return left > 0; }
    protected override void Face(DrawingContext d)
    {
        var s = Skin; double x = 12, room = Place.Width - 24 - (undo is null ? 0 : 68); if (fav is not null) { var r = new Rect(12, 13, 32, 32); if (!s.Contrast) for (int i = 4; i >= 1; i--) d.DrawEllipse(Skin.Fill(s.Accent, .05), null, new(28, 29), 15 + i * 2.6, 15 + i * 2.6); FanCard.Picture(d, fav, r, s, this, () => { InvalidateVisual(); Stir(); }); x = 56; room -= 44; }
        if (name.Length == 0) { var one = Text(head, 13, false, s.Ink, room); d.DrawText(one, new(x, (High - one.Height) / 2)); return; } var a = Text(head, 12, false, sad || s.Contrast ? s.Ink : s.Accent, room); var b = Text(name, 14, true, s.Ink, room); double y = (High - a.Height - b.Height - 1) / 2; d.DrawText(a, new(x, y)); d.DrawText(b, new(x, y + a.Height + 1));
    }
}

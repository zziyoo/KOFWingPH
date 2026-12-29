namespace NewKOF.Game;

/// <summary>The ruler, seat tracks and pointer hit tests share logical canvas coordinates.</summary>
internal readonly record struct TrainingStripLayout(int Scale)
{
    public const int Left = 176, Width = 960, Right = Left + Width;
    public const int Top = 26, RowHeight = 24, RowSpacing = 27;
    public int Pitch => Scale switch { 0 => 10, 2 => 16, _ => 12 };
    public int Columns => Width / Pitch;
    public int CellX(int age) => Right - (age + 1) * Pitch;

    public int AgeAt(float x, float y, int count)
    {
        if (x < Left || x >= Right || y < Top || y >= Top + RowSpacing + RowHeight) return -1;
        int age = Columns - 1 - ((int)x - Left) / Pitch;
        return age < count ? age : -1;
    }
}

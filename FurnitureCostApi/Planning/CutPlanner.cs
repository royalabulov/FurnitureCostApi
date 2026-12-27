namespace FurnitureCostApi.Planning;

/// <summary>
/// Places pieces on as few sheets as it can find. Every layout can be cut with edge-to-edge cuts only, like on a panel saw.
/// <para>
/// One layout is built greedily: each piece goes into the free rectangle that suits it best, and the rest of that rectangle
/// is split in two by an edge-to-edge cut. The result depends on the order of the pieces, so the planner first tries
/// sensible orders (largest first and so on) and then keeps changing the best order it has.
/// </para>
/// </summary>
public static class CutPlanner
{
    public static bool Fits(int widthMm, int lengthMm, SheetFormat sheet, CutSettings settings)
    {
        var usableWidth = sheet.WidthMm - 2 * settings.TrimMm;
        var usableLength = sheet.LengthMm - 2 * settings.TrimMm;
        return (widthMm <= usableWidth && lengthMm <= usableLength)
            || (!sheet.HasGrain && lengthMm <= usableWidth && widthMm <= usableLength);
    }

    /// <summary>
    /// Every piece must fit on an empty sheet. The same input always gives the same plan.
    /// Sheets are returned fullest first, so the last one has the most left over.
    /// </summary>
    /// <param name="iterations">How many layouts to try. More can save a sheet but takes longer.</param>
    public static IReadOnlyList<SheetLayout> Plan(
        IReadOnlyList<Piece> pieces, SheetFormat sheet, CutSettings settings, int iterations, CancellationToken cancellationToken)
    {
        if (pieces.FirstOrDefault(piece => !Fits(piece.WidthMm, piece.LengthMm, sheet, settings)) is { } tooLarge)
            throw new ArgumentException($"{tooLarge} does not fit on a sheet.", nameof(pieces));
        if (pieces.Count == 0)
            return [];

        var random = new Random(1);
        var starts = StartingPoints(pieces);
        Attempt? best = null;

        for (var i = 0; i < Math.Max(iterations, 1); i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (order, rules) = i < starts.Count ? starts[i] : Change(best!, random);
            var attempt = Build(pieces, order, rules, sheet, settings);

            // Equally good layouts are accepted too, so the search does not get stuck on the first one.
            if (best is null || attempt.Score.CompareTo(best.Score) <= 0)
                best = attempt;
        }

        return [.. best!.Sheets.OrderByDescending(s => s.UsedArea).Select(s => new SheetLayout(s.Pieces, s.LargestOffcut()))];
    }

    private static List<(int[] Order, Rules Rules)> StartingPoints(IReadOnlyList<Piece> pieces)
    {
        Func<Piece, long>[] sizes =
        [
            p => (long)p.WidthMm * p.LengthMm,
            p => Math.Max(p.WidthMm, p.LengthMm),
            p => p.WidthMm,
            p => p.LengthMm,
            p => p.WidthMm + p.LengthMm
        ];

        return
        [
            .. from fit in Enum.GetValues<FitRule>()
               from split in Enum.GetValues<SplitRule>()
               from size in sizes
               select (Enumerable.Range(0, pieces.Count).OrderByDescending(i => size(pieces[i])).ToArray(), new Rules(fit, split))
        ];
    }

    /// <summary>Moves a few neighbouring pieces to another place in the order, and sometimes switches the rules.</summary>
    private static (int[] Order, Rules Rules) Change(Attempt best, Random random)
    {
        var order = best.Order.ToList();
        var count = random.Next(1, Math.Min(order.Count, 5) + 1);
        var from = random.Next(order.Count - count + 1);
        var moved = order.GetRange(from, count);
        order.RemoveRange(from, count);
        order.InsertRange(random.Next(order.Count + 1), moved);

        var rules = random.Next(4) > 0 ? best.Rules : new Rules(
            random.GetItems(Enum.GetValues<FitRule>(), 1)[0],
            random.GetItems(Enum.GetValues<SplitRule>(), 1)[0]);
        return ([.. order], rules);
    }

    private static Attempt Build(IReadOnlyList<Piece> pieces, int[] order, Rules rules, SheetFormat format, CutSettings settings)
    {
        var sheets = new List<OpenSheet>();

        foreach (var index in order)
        {
            var piece = pieces[index];
            var best = FindBestPlace(sheets, piece, rules.Fit, format.HasGrain);
            if (best is null)
            {
                sheets.Add(new OpenSheet(format, settings));
                best = FindBestPlace(sheets, piece, rules.Fit, format.HasGrain)!;
            }
            best.Value.Sheet.Place(piece, best.Value.FreeIndex, best.Value.Turned, rules.Split);
        }

        // Emptying the least used sheet is the way to need one sheet less. After that, one large offcut is better than several small ones.
        var emptiest = sheets.MinBy(sheet => sheet.UsedArea)!;
        return new(order, rules, sheets, (sheets.Count, emptiest.UsedArea, -Area(emptiest.LargestOffcut())));
    }

    private static Place? FindBestPlace(List<OpenSheet> sheets, Piece piece, FitRule rule, bool hasGrain)
    {
        Place? best = null;
        var bestScore = (long.MaxValue, long.MaxValue);
        var canTurn = !hasGrain && piece.WidthMm != piece.LengthMm;

        foreach (var sheet in sheets)
        {
            for (var i = 0; i < sheet.Free.Count; i++)
            {
                Try(sheet, i, piece.WidthMm, piece.LengthMm, turned: false);
                if (canTurn)
                    Try(sheet, i, piece.LengthMm, piece.WidthMm, turned: true);
            }
        }
        return best;

        void Try(OpenSheet sheet, int freeIndex, int width, int length, bool turned)
        {
            var free = sheet.Free[freeIndex];
            long spareWidth = free.WidthMm - width, spareLength = free.LengthMm - length;
            if (spareWidth < 0 || spareLength < 0)
                return;

            var shortSide = Math.Min(spareWidth, spareLength);
            var score = rule switch
            {
                FitRule.ShortestSpareSide => (shortSide, Math.Max(spareWidth, spareLength)),
                FitRule.LongestSpareSide => (Math.Max(spareWidth, spareLength), shortSide),
                _ => (Area(free) - (long)width * length, shortSide)
            };
            if (score.CompareTo(bestScore) < 0)
                (best, bestScore) = (new(sheet, freeIndex, turned), score);
        }
    }

    private static long Area(Offcut? offcut) => offcut is null ? 0 : (long)offcut.WidthMm * offcut.LengthMm;

    private enum FitRule { SmallestSpareArea, ShortestSpareSide, LongestSpareSide }

    private enum SplitRule { LargestRest, SmallestRest, AcrossWidth, AcrossLength }

    private readonly record struct Rules(FitRule Fit, SplitRule Split);

    private readonly record struct Place(OpenSheet Sheet, int FreeIndex, bool Turned);

    private record Attempt(int[] Order, Rules Rules, List<OpenSheet> Sheets, (int Sheets, long EmptiestUsed, long Offcut) Score);

    private class OpenSheet(SheetFormat format, CutSettings settings)
    {
        public List<Offcut> Free { get; } =
            [new(settings.TrimMm, settings.TrimMm, format.WidthMm - 2 * settings.TrimMm, format.LengthMm - 2 * settings.TrimMm)];

        public List<PlacedPiece> Pieces { get; } = [];

        public long UsedArea { get; private set; }

        public Offcut? LargestOffcut() => Free.MaxBy(Area);

        /// <summary>Puts the piece in a corner of the free rectangle and splits the rest with one edge-to-edge cut.</summary>
        public void Place(Piece piece, int freeIndex, bool turned, SplitRule rule)
        {
            var free = Free[freeIndex];
            var (width, length) = turned ? (piece.LengthMm, piece.WidthMm) : (piece.WidthMm, piece.LengthMm);
            Pieces.Add(new(piece.Name, free.X, free.Y, width, length, turned));
            UsedArea += (long)width * length;

            var besideWidth = free.WidthMm - width - settings.KerfMm;
            var aboveLength = free.LengthMm - length - settings.KerfMm;
            var besideX = free.X + width + settings.KerfMm;
            var aboveY = free.Y + length + settings.KerfMm;

            // Cutting across the width first leaves the rest above at full width. Cutting along the length first leaves the rest beside at full length.
            var largestAcrossWidth = Math.Max((long)free.WidthMm * aboveLength, (long)besideWidth * length);
            var largestAcrossLength = Math.Max((long)besideWidth * free.LengthMm, (long)width * aboveLength);
            var acrossWidth = rule switch
            {
                SplitRule.AcrossWidth => true,
                SplitRule.AcrossLength => false,
                SplitRule.LargestRest => largestAcrossWidth >= largestAcrossLength,
                _ => largestAcrossWidth < largestAcrossLength
            };

            Free.RemoveAt(freeIndex);
            if (besideWidth > 0)
                Free.Add(new(besideX, free.Y, besideWidth, acrossWidth ? length : free.LengthMm));
            if (aboveLength > 0)
                Free.Add(new(free.X, aboveY, acrossWidth ? free.WidthMm : width, aboveLength));
        }
    }
}

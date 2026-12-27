using FurnitureCostApi.Contracts;
using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Tests;

public class CutPlannerTests
{
    private static readonly SheetFormat Square = new(1000, 1000, HasGrain: false);
    private static readonly CutSettings NoLoss = new(KerfMm: 0, TrimMm: 0);

    [Fact]
    public void Pieces_that_fill_a_sheet_exactly_need_one_sheet()
        => Assert.Single(Plan(Copies(4, 500, 500), Square, NoLoss));

    [Theory]
    [InlineData(498, 1)] // 498 + 4 + 498 = 1000
    [InlineData(499, 4)] // 499 + 4 + 499 = 1002
    public void Saw_cut_takes_material(int sizeMm, int expectedSheets)
        => Assert.Equal(expectedSheets, Plan(Copies(4, sizeMm, sizeMm), Square, new(KerfMm: 4, TrimMm: 0)).Count);

    [Theory]
    [InlineData(980, true)]
    [InlineData(981, false)]
    public void Trimmed_edges_cannot_be_used(int sizeMm, bool fits)
        => Assert.Equal(fits, CutPlanner.Fits(sizeMm, sizeMm, Square, new(KerfMm: 4, TrimMm: 10)));

    [Theory]
    [InlineData(false, 1)] // the second piece fits beside the first when it is turned
    [InlineData(true, 2)]
    public void Pieces_are_only_turned_when_there_is_no_grain(bool hasGrain, int expectedSheets)
        => Assert.Equal(expectedSheets, Plan([new("Side", 600, 1000), new("Shelf", 1000, 400)], new(1000, 1000, hasGrain), NoLoss).Count);

    [Fact]
    public void Turned_piece_fits_only_without_grain()
    {
        Assert.True(CutPlanner.Fits(1000, 500, new(500, 1000, HasGrain: false), NoLoss));
        Assert.False(CutPlanner.Fits(1000, 500, new(500, 1000, HasGrain: true), NoLoss));
    }

    [Fact]
    public void Same_input_gives_the_same_plan()
    {
        var pieces = RandomPieces(new Random(7), 60, Square, NoLoss);

        Assert.Equal(Flatten(Plan(pieces, Square, NoLoss)), Flatten(Plan(pieces, Square, NoLoss)));
    }

    [Fact]
    public void Fullest_sheet_comes_first()
    {
        var sheets = Plan(RandomPieces(new Random(3), 60, Square, NoLoss), Square, NoLoss);

        var usedAreas = sheets.Select(UsedArea).ToList();
        Assert.True(sheets.Count > 2);
        Assert.Equal(usedAreas.OrderDescending(), usedAreas);
    }

    [Fact]
    public void Largest_offcut_is_reported()
    {
        var sheet = Assert.Single(Plan([new("Shelf", 1000, 300)], Square with { HasGrain = true }, new(KerfMm: 4, TrimMm: 0)));

        Assert.Equal(new Offcut(0, 304, 1000, 696), sheet.LargestOffcut);
    }

    [Fact]
    public void Random_orders_can_always_be_cut()
    {
        for (var seed = 0; seed < 5_000; seed++)
        {
            var random = new Random(seed);
            var format = new SheetFormat(random.Next(300, 3000), random.Next(300, 3000), random.Next(2) == 0);
            var settings = new CutSettings(random.Next(0, 8), random.Next(0, 20));
            var pieces = RandomPieces(random, random.Next(1, 40), format, settings);
            if (!format.HasGrain)
                pieces = [.. pieces.Select(p => random.Next(2) == 0 ? p : new Piece(p.Name, p.LengthMm, p.WidthMm))];

            LayoutRules.AssertCanBeCut(CutPlanner.Plan(pieces, format, settings, iterations: 5, default), pieces, format, settings);
        }
    }

    /// <summary>The README quotes these numbers.</summary>
    [Theory]
    [InlineData(true, 445, 420)]
    [InlineData(false, 436, 399)]
    public void Searching_saves_sheets(bool hasGrain, int sheetsOfFirstLayout, int sheetsOfBestLayout)
    {
        var format = new SheetFormat(2070, 2800, hasGrain);
        var orders = Enumerable.Range(0, 60).Select(RandomCabinets).ToList();

        Assert.Equal(sheetsOfFirstLayout, CountSheets(iterations: 1));
        Assert.Equal(sheetsOfBestLayout, CountSheets(iterations: 5_000));

        int CountSheets(int iterations)
            => orders.AsParallel().Sum(pieces => CutPlanner.Plan(pieces, format, new(KerfMm: 4, TrimMm: 10), iterations, default).Count);
    }

    [Fact]
    public void Cut_check_rejects_a_layout_that_a_panel_saw_cannot_cut()
    {
        // Four pieces around a hole in the middle: every edge-to-edge cut goes through one of them.
        PlacedPiece[] pinwheel =
        [
            new("A", 0, 0, 600, 400, false),
            new("B", 600, 0, 400, 600, false),
            new("C", 400, 600, 600, 400, false),
            new("D", 0, 400, 400, 600, false)
        ];
        var pieces = pinwheel.Select(p => new Piece(p.Name, p.WidthMm, p.LengthMm)).ToList();

        Assert.ThrowsAny<Xunit.Sdk.XunitException>(
            () => LayoutRules.AssertCanBeCut([new SheetLayout(pinwheel, null)], pieces, Square, NoLoss));
    }

    [Fact]
    public void Planning_can_be_stopped()
        => Assert.Throws<OperationCanceledException>(
            () => CutPlanner.Plan(Copies(4, 500, 500), Square, NoLoss, iterations: 10, new CancellationToken(canceled: true)));

    private static IReadOnlyList<SheetLayout> Plan(IReadOnlyList<Piece> pieces, SheetFormat sheet, CutSettings settings)
        => CutPlanner.Plan(pieces, sheet, settings, iterations: 100, default);

    private static List<Piece> Copies(int count, int widthMm, int lengthMm)
        => [.. Enumerable.Range(1, count).Select(i => new Piece($"Piece {i}", widthMm, lengthMm))];

    private static List<Piece> RandomPieces(Random random, int count, SheetFormat sheet, CutSettings settings)
        => [.. Enumerable.Range(1, count).Select(i => new Piece(
            $"Piece {i}",
            random.Next(20, sheet.WidthMm - 2 * settings.TrimMm + 1),
            random.Next(20, sheet.LengthMm - 2 * settings.TrimMm + 1)))];

    private static List<Piece> RandomCabinets(int seed)
    {
        var random = new Random(seed);
        return
        [
            .. Enumerable.Range(0, random.Next(2, 8))
                .Select(_ => new CabinetRequest(
                    "Cabinet", random.Next(40, 130) * 10, random.Next(40, 240) * 10, random.Next(30, 61) * 10,
                    BoardMaterialId: 1, BackMaterialId: null, random.Next(0, 5), random.Next(0, 3), random.Next(1, 4)))
                .ToList()
                .SelectMany(cabinet => CabinetBuilder.Build(cabinet, boardThicknessMm: 16, backThicknessMm: 0) ?? [])
                .SelectMany(part => Enumerable.Repeat(new Piece(part.Name, part.WidthMm, part.LengthMm), part.Quantity))
        ];
    }

    private static long UsedArea(SheetLayout sheet) => sheet.Pieces.Sum(piece => (long)piece.WidthMm * piece.LengthMm);

    private static IEnumerable<PlacedPiece> Flatten(IReadOnlyList<SheetLayout> sheets) => sheets.SelectMany(sheet => sheet.Pieces);
}

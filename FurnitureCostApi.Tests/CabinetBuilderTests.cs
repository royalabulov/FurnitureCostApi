using FurnitureCostApi.Contracts;
using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Tests;

public class CabinetBuilderTests
{
    private const int Board = 1;
    private const int Back = 2;

    private static readonly CabinetRequest Wardrobe = new("Wardrobe", 1000, 2000, 600, Board, Back, Shelves: 3, Doors: 2);

    [Fact]
    public void Wardrobe_parts_match_the_hand_calculation()
    {
        var parts = CabinetBuilder.Build(Wardrobe, boardThicknessMm: 16, backThicknessMm: 4);

        Assert.Equal(
        [
            new("Wardrobe side", Board, 580, 2000, 2, EdgedLengthSides: 1),      // 600 deep - 16 door - 4 back
            new("Wardrobe top/bottom", Board, 580, 968, 2, EdgedLengthSides: 1), // 1000 wide - 2 sides of 16
            new("Wardrobe shelf", Board, 560, 966, 3, EdgedLengthSides: 1),      // 20 behind the door, 1 play on each side
            new("Wardrobe door", Board, 496, 1996, 2, EdgedWidthSides: 2, EdgedLengthSides: 2), // half of 1000, 2 gap on every side
            new("Wardrobe back", Back, 996, 1996, 1)                             // 2 in from every edge
        ], parts);
    }

    [Fact]
    public void Open_cabinet_without_a_back_uses_the_full_depth()
    {
        var parts = CabinetBuilder.Build(Wardrobe with { Doors = 0, BackMaterialId = null }, 16, backThicknessMm: 0)!;

        Assert.Equal(["Wardrobe side", "Wardrobe top/bottom", "Wardrobe shelf"], parts.Select(part => part.Name));
        Assert.All(parts, part => Assert.Equal(600, part.WidthMm));
    }

    [Fact]
    public void Ordering_several_cabinets_multiplies_every_part()
        => Assert.Equal([6, 6, 9, 6, 3], CabinetBuilder.Build(Wardrobe with { Quantity = 3 }, 16, 4)!.Select(part => part.Quantity));

    [Fact]
    public void Thicker_board_makes_the_inside_smaller()
        => Assert.Equal(964, CabinetBuilder.Build(Wardrobe, 18, 4)!.Single(part => part.Name == "Wardrobe top/bottom").LengthMm);

    [Theory]
    [InlineData(80, 2000, 600, 0, 0)] // 48 mm wide inside
    [InlineData(1000, 2000, 60, 0, 1)] // 40 mm deep inside
    [InlineData(1000, 2000, 80, 1, 1)] // the shelf would be 40 mm deep
    [InlineData(1000, 400, 600, 6, 0)] // less than 50 mm between shelves
    [InlineData(200, 2000, 600, 0, 4)] // 46 mm wide doors
    public void Cabinet_that_is_too_small_for_its_parts_is_refused(int width, int height, int depth, int shelves, int doors)
        => Assert.Null(CabinetBuilder.Build(new("Box", width, height, depth, Board, Back, shelves, doors), 16, 4));
}

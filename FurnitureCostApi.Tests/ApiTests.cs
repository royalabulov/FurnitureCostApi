using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace FurnitureCostApi.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Created_material_can_be_read_back()
    {
        var response = await _client.PostAsJsonAsync("/api/materials", ApiClient.Sheet());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var material = await _client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal("Laminate", material.GetProperty("name").GetString());
        Assert.Equal("Sheet", material.GetProperty("type").GetString());
        Assert.Equal(90m, material.GetProperty("price").GetDecimal());
        Assert.Equal(16, material.GetProperty("thicknessMm").GetInt32());
        Assert.True(material.GetProperty("hasGrain").GetBoolean());
    }

    [Fact]
    public async Task Deleted_material_is_gone()
    {
        var id = await _client.CreateMaterialAsync(ApiClient.Sheet());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/materials/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/materials/{id}")).StatusCode);
    }

    [Fact]
    public async Task Sheet_without_a_size_is_rejected()
    {
        var response = await _client.PostAsJsonAsync("/api/materials", new { name = "Laminate", type = "Sheet", price = 90 });

        await AssertInvalidAsync(response, "SheetWidthMm", "SheetLengthMm", "ThicknessMm");
    }

    [Fact]
    public async Task Hardware_cannot_have_a_grain()
    {
        var response = await _client.PostAsJsonAsync("/api/materials", new { name = "Screw", type = "Hardware", price = 1, hasGrain = true });

        await AssertInvalidAsync(response, "HasGrain");
    }

    [Theory]
    [InlineData("Screw", -1, "Price")]
    [InlineData("Screw\u0000", 1, "Name")] // PostgreSQL cannot store this character
    [InlineData("Screw\uFFFE", 1, "Name")] // and a drawing cannot contain this one
    public async Task Invalid_price_or_name_is_rejected(string name, decimal price, string expectedField)
    {
        var response = await _client.PostAsJsonAsync("/api/materials", new { name, type = "Hardware", price });

        await AssertInvalidAsync(response, expectedField);
    }

    [Fact]
    public async Task Plan_is_accepted_and_calculated_in_the_background()
    {
        var plan = await _client.WaitForAsync(await _client.SubmitAsync(await _client.BookshelfAsync()), "Completed");

        Assert.Equal(140.40m, plan.GetProperty("totalCost").GetDecimal());
        Assert.Equal(182.52m, plan.GetProperty("salePrice").GetDecimal());
        Assert.Equal(44.8m, plan.GetProperty("wastePercent").GetDecimal());
        Assert.Equal(7, Assert.Single(plan.GetProperty("sheets").EnumerateArray()).GetProperty("pieces").GetArrayLength());
        Assert.EndsWith("Z", plan.GetProperty("createdAtUtc").GetString());
        Assert.EndsWith("Z", plan.GetProperty("finishedAtUtc").GetString());
    }

    [Fact]
    public async Task Cabinet_is_turned_into_parts_and_combined_with_single_parts()
    {
        var request = await _client.BookshelfAsync();
        request["cabinets"] = Cabinets(new { name = "Wardrobe", widthMm = 1000, heightMm = 2000, depthMm = 600, shelves = 3, doors = 2, boardMaterialId = SheetOf(request) });

        var plan = await _client.WaitForAsync(await _client.SubmitAsync(request), "Completed");

        Assert.Equal(
            ["Wardrobe side", "Wardrobe top/bottom", "Wardrobe shelf", "Wardrobe door", "Side", "Shelf", "Back"],
            plan.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("name").GetString()));
        Assert.Equal(16, plan.GetProperty("sheets").EnumerateArray().Sum(sheet => sheet.GetProperty("pieces").GetArrayLength()));
    }

    [Fact]
    public async Task Sheet_drawing_is_an_svg_image()
    {
        var plan = await _client.WaitForAsync(await _client.SubmitAsync(await _client.BookshelfAsync()), "Completed");
        var address = plan.GetProperty("sheets")[0].GetProperty("drawing").GetString();

        var response = await _client.GetAsync(address);

        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("svg", XDocument.Parse(await response.Content.ReadAsStringAsync()).Root!.Name.LocalName);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(address![..^1] + "2")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(address[..^1] + "0")).StatusCode);
    }

    [Fact]
    public async Task Saved_plan_keeps_its_price_when_a_material_gets_more_expensive()
    {
        var request = await _client.BookshelfAsync();
        var saved = await _client.SubmitAsync(request);

        var update = await _client.PutAsJsonAsync($"/api/materials/{SheetOf(request)}", ApiClient.Sheet(price: 180));

        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal(140.40m, (await _client.WaitForAsync(saved, "Completed")).GetProperty("totalCost").GetDecimal());
        Assert.Equal(230.40m, (await _client.WaitForAsync(await _client.SubmitAsync(request), "Completed")).GetProperty("totalCost").GetDecimal());
    }

    [Fact]
    public async Task Newest_plan_is_listed_first()
    {
        var request = await _client.BookshelfAsync();
        request["name"] = "Older";
        await _client.SubmitAsync(request);
        request["name"] = "Newer";
        await _client.SubmitAsync(request);

        var plans = await _client.GetFromJsonAsync<JsonElement>("/api/plans?pageSize=2");

        Assert.Equal(["Newer", "Older"], plans.EnumerateArray().Select(plan => plan.GetProperty("name").GetString()));
    }

    [Theory]
    [InlineData("GET", "/api/plans/999999")]
    [InlineData("GET", "/api/plans/999999/sheets/1")]
    [InlineData("POST", "/api/plans/999999/cancel")]
    public async Task Missing_plan_returns_not_found(string method, string address)
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(new(new HttpMethod(method), address))).StatusCode);

    [Fact]
    public async Task Finished_plan_cannot_be_cancelled()
    {
        var address = await _client.SubmitAsync(await _client.BookshelfAsync());
        await _client.WaitForAsync(address, "Completed");

        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsync($"{address}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Plan_without_parts_or_cabinets_is_rejected()
    {
        var request = await _client.BookshelfAsync();
        request["parts"] = new JsonArray();

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/plans", request), "Parts");
    }

    [Theory]
    [InlineData("parts", "Parts[0]")]
    [InlineData("hardware", "Hardware[0]")]
    [InlineData("cabinets", "Cabinets[0]")]
    public async Task Null_list_item_is_rejected(string list, string expectedField)
    {
        var request = await _client.BookshelfAsync();
        request[list] = new JsonArray([null]);

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/plans", request), expectedField);
    }

    [Fact]
    public async Task Material_of_the_wrong_type_is_rejected()
    {
        var request = await _client.BookshelfAsync();
        var screw = (int)request["hardware"]![0]!["materialId"]!;
        request["parts"]![1]!["materialId"] = screw;
        request["hardware"]![0]!["materialId"] = 999_999;
        request["edgeBandMaterialId"] = screw;
        request["cabinets"] = Cabinets(new { name = "Box", widthMm = 800, heightMm = 800, depthMm = 400, boardMaterialId = screw, backMaterialId = screw });

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/plans", request),
            "Cabinets[0].BoardMaterialId", "Cabinets[0].BackMaterialId", "Parts[1].MaterialId", "Hardware[0].MaterialId", "EdgeBandMaterialId");
    }

    [Theory]
    [InlineData(2050, 2780, true)] // the sheet without its trimmed edges
    [InlineData(2051, 2780, false)]
    [InlineData(2780, 2050, false)] // would have to be turned, but the sheet has a grain
    public async Task Part_must_fit_on_its_sheet(int widthMm, int lengthMm, bool fits)
    {
        var request = await _client.BookshelfAsync();
        request["parts"]![0]!["widthMm"] = widthMm;
        request["parts"]![0]!["lengthMm"] = lengthMm;

        var response = await _client.PostAsJsonAsync("/api/plans", request);

        if (fits)
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        else
            await AssertInvalidAsync(response, "Parts[0]");
    }

    [Theory]
    [InlineData(50, 2000)] // no room between the sides
    [InlineData(1000, 2790)] // the sides are longer than a sheet
    public async Task Cabinet_must_be_possible_to_build(int widthMm, int heightMm)
    {
        var request = await _client.BookshelfAsync();
        request["cabinets"] = Cabinets(new { name = "Box", widthMm, heightMm, depthMm = 400, boardMaterialId = SheetOf(request) });

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/plans", request), "Cabinets[0]");
    }

    [Fact]
    public async Task Plan_with_too_many_pieces_is_rejected()
    {
        var request = await _client.BookshelfAsync();
        request["parts"]![0]!["quantity"] = 1_000;
        request["parts"]![1]!["quantity"] = 1_000;

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/plans", request), "Parts");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Edged_parts_need_an_edge_band_material(bool onlyCabinets)
    {
        var request = await _client.BookshelfAsync();
        request["edgeBandMaterialId"] = null;
        if (onlyCabinets)
        {
            request["cabinets"] = Cabinets(new { name = "Box", widthMm = 800, heightMm = 800, depthMm = 400, boardMaterialId = SheetOf(request) });
            request["parts"] = null;
        }

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/plans", request), "EdgeBandMaterialId");
    }

    private static int SheetOf(JsonObject request) => (int)request["parts"]![0]!["materialId"]!;

    private static JsonArray Cabinets(object cabinet) => [JsonSerializer.SerializeToNode(cabinet)];

    private static async Task AssertInvalidAsync(HttpResponseMessage response, params string[] expectedFields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(expectedFields, errors.EnumerateObject().Select(error => error.Name));
    }
}

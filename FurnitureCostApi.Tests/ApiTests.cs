using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FurnitureCostApi.Tests;

public sealed class ApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Created_material_can_be_read_back()
    {
        var response = await _client.PostAsJsonAsync("/api/materials", Sheet());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var material = await _client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal("Laminate", material.GetProperty("name").GetString());
        Assert.Equal("Sheet", material.GetProperty("type").GetString());
        Assert.Equal(90m, material.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task Deleted_material_is_gone()
    {
        var id = await CreateMaterialAsync(Sheet());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/materials/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/materials/{id}")).StatusCode);
    }

    [Fact]
    public async Task Sheet_without_a_size_is_rejected()
    {
        var response = await _client.PostAsJsonAsync("/api/materials", new { name = "Laminate", type = "Sheet", price = 90 });

        await AssertInvalidAsync(response, "SheetWidthMm", "SheetLengthMm");
    }

    [Fact]
    public async Task Negative_price_is_rejected()
    {
        var response = await _client.PostAsJsonAsync("/api/materials", new { name = "Screw", type = "Hardware", price = -1 });

        await AssertInvalidAsync(response, "Price");
    }

    [Fact]
    public async Task Saved_quote_has_the_calculated_price()
    {
        var response = await _client.PostAsJsonAsync("/api/quotes", await BookshelfAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var quote = await _client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal(107.54m, quote.GetProperty("totalCost").GetDecimal());
        Assert.Equal(139.80m, quote.GetProperty("salePrice").GetDecimal());
        Assert.Equal(["Laminate", "Edge band", "Screw", "Labour"],
            quote.GetProperty("lines").EnumerateArray().Select(line => line.GetProperty("description").GetString()));
    }

    [Fact]
    public async Task Saved_quote_keeps_its_price_when_a_material_gets_more_expensive()
    {
        var request = await BookshelfAsync();
        var saved = (await _client.PostAsJsonAsync("/api/quotes", request)).Headers.Location;

        var update = await _client.PutAsJsonAsync($"/api/materials/{request["parts"]![0]!["materialId"]}", Sheet(price: 180));

        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal(107.54m, await TotalCostAsync(saved));
        Assert.Equal(164.69m, await TotalCostAsync((await _client.PostAsJsonAsync("/api/quotes", request)).Headers.Location));
    }

    [Fact]
    public async Task Newest_quote_is_listed_first()
    {
        var request = await BookshelfAsync();
        await _client.PostAsJsonAsync("/api/quotes", request);
        request["productName"] = "Newer";
        await _client.PostAsJsonAsync("/api/quotes", request);

        var quotes = await _client.GetFromJsonAsync<JsonElement>("/api/quotes");

        Assert.Equal(["Newer", "Bookshelf"], quotes.EnumerateArray().Select(quote => quote.GetProperty("productName").GetString()));
    }

    [Fact]
    public async Task Creation_time_is_marked_as_utc()
    {
        var saved = (await _client.PostAsJsonAsync("/api/quotes", await BookshelfAsync())).Headers.Location;

        var quote = await _client.GetFromJsonAsync<JsonElement>(saved);

        Assert.EndsWith("Z", quote.GetProperty("createdAtUtc").GetString());
    }

    [Fact]
    public async Task Missing_quote_returns_not_found()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/quotes/999")).StatusCode);

    [Fact]
    public async Task Quote_without_parts_is_rejected()
    {
        var request = await BookshelfAsync();
        request["parts"] = new JsonArray();

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/quotes", request), "Parts");
    }

    [Theory]
    [InlineData("parts", "Parts[0]")]
    [InlineData("hardware", "Hardware[0]")]
    public async Task Null_list_item_is_rejected(string list, string expectedField)
    {
        var request = await BookshelfAsync();
        request[list]![0] = null;

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/quotes", request), expectedField);
    }

    [Fact]
    public async Task Unknown_material_is_rejected()
    {
        var request = await BookshelfAsync();
        request["parts"]![0]!["materialId"] = 999;

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/quotes", request), "Parts[0].MaterialId");
    }

    [Fact]
    public async Task Hardware_cannot_be_used_as_a_sheet()
    {
        var request = await BookshelfAsync();
        request["parts"]![1]!["materialId"] = (int)request["hardware"]![0]!["materialId"]!;

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/quotes", request), "Parts[1].MaterialId");
    }

    [Theory]
    [InlineData(2800, 2070, HttpStatusCode.Created)] // fits when turned
    [InlineData(2100, 2100, HttpStatusCode.BadRequest)]
    public async Task Part_must_fit_on_its_sheet(int widthMm, int lengthMm, HttpStatusCode expected)
    {
        var request = await BookshelfAsync();
        request["parts"]![0]!["widthMm"] = widthMm;
        request["parts"]![0]!["lengthMm"] = lengthMm;

        Assert.Equal(expected, (await _client.PostAsJsonAsync("/api/quotes", request)).StatusCode);
    }

    [Fact]
    public async Task Edged_parts_need_an_edge_band_material()
    {
        var request = await BookshelfAsync();
        request["edgeBandMaterialId"] = null;

        await AssertInvalidAsync(await _client.PostAsJsonAsync("/api/quotes", request), "EdgeBandMaterialId");
    }

    private static object Sheet(decimal price = 90)
        => new { name = "Laminate", type = "Sheet", price, sheetWidthMm = 2070, sheetLengthMm = 2800 };

    private async Task<int> CreateMaterialAsync(object material)
    {
        var response = await _client.PostAsJsonAsync("/api/materials", material);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<JsonObject> BookshelfAsync()
    {
        var sheet = await CreateMaterialAsync(Sheet());
        var edgeBand = await CreateMaterialAsync(new { name = "Edge band", type = "EdgeBand", price = 0.60m });
        var screw = await CreateMaterialAsync(new { name = "Screw", type = "Hardware", price = 0.50m });

        return JsonSerializer.SerializeToNode(new
        {
            productName = "Bookshelf",
            parts = new object[]
            {
                new { name = "Side", materialId = sheet, widthMm = 300, lengthMm = 1800, quantity = 2, edgedWidthSides = 2, edgedLengthSides = 2 },
                new { name = "Shelf", materialId = sheet, widthMm = 300, lengthMm = 800, quantity = 4, edgedWidthSides = 2, edgedLengthSides = 1 },
                new { name = "Back", materialId = sheet, widthMm = 800, lengthMm = 1450, quantity = 1 }
            },
            hardware = new[] { new { materialId = screw, quantity = 24 } },
            edgeBandMaterialId = edgeBand,
            wastePercent = 15,
            labourHours = 3,
            labourRate = 10,
            markupPercent = 30
        })!.AsObject();
    }

    private async Task<decimal> TotalCostAsync(Uri? quote)
        => (await _client.GetFromJsonAsync<JsonElement>(quote)).GetProperty("totalCost").GetDecimal();

    private static async Task AssertInvalidAsync(HttpResponseMessage response, params string[] expectedFields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(expectedFields, errors.EnumerateObject().Select(error => error.Name));
    }
}

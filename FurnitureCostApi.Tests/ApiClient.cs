using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FurnitureCostApi.Tests;

/// <summary>Requests that several test classes send.</summary>
public static class ApiClient
{
    public static object Sheet(decimal price = 90)
        => new { name = "Laminate", type = "Sheet", price, sheetWidthMm = 2070, sheetLengthMm = 2800, thicknessMm = 16, hasGrain = true };

    public static async Task<int> CreateMaterialAsync(this HttpClient client, object material)
    {
        var response = await client.PostAsJsonAsync("/api/materials", material);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    public static async Task<JsonObject> BookshelfAsync(this HttpClient client)
    {
        var sheet = await client.CreateMaterialAsync(Sheet());
        var edgeBand = await client.CreateMaterialAsync(new { name = "Edge band", type = "EdgeBand", price = 0.60m });
        var screw = await client.CreateMaterialAsync(new { name = "Screw", type = "Hardware", price = 0.50m });

        return JsonSerializer.SerializeToNode(new
        {
            name = "Bookshelf",
            parts = new object[]
            {
                new { name = "Side", materialId = sheet, widthMm = 300, lengthMm = 1800, quantity = 2, edgedWidthSides = 2, edgedLengthSides = 2 },
                new { name = "Shelf", materialId = sheet, widthMm = 300, lengthMm = 800, quantity = 4, edgedWidthSides = 2, edgedLengthSides = 1 },
                new { name = "Back", materialId = sheet, widthMm = 800, lengthMm = 1450, quantity = 1 }
            },
            hardware = new[] { new { materialId = screw, quantity = 24 } },
            edgeBandMaterialId = edgeBand,
            labourHours = 3,
            labourRate = 10,
            markupPercent = 30
        })!.AsObject();
    }

    /// <summary>Sends a plan and returns its address.</summary>
    public static async Task<Uri> SubmitAsync(this HttpClient client, JsonObject plan)
    {
        var response = await client.PostAsJsonAsync("/api/plans", plan);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return response.Headers.Location!;
    }

    public static async Task<JsonElement> WaitForAsync(this HttpClient client, Uri plan, string status)
    {
        for (var i = 0; i < 300; i++)
        {
            var details = await client.GetFromJsonAsync<JsonElement>(plan);
            if (details.GetProperty("status").GetString() == status)
                return details;
            await Task.Delay(50);
        }
        throw new TimeoutException($"The plan did not become {status}.");
    }
}

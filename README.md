# Furniture Cost API

[![Tests](https://github.com/royalabulov/FurnitureCostApi/actions/workflows/tests.yml/badge.svg?branch=master)](https://github.com/royalabulov/FurnitureCostApi/actions/workflows/tests.yml)

A web API for a furniture workshop. It takes the parts of a product and works out how much material it needs, what it costs to make and what to sell it for.

Built with **ASP.NET Core 10**, **EF Core**, **SQLite**, **FluentValidation** and **xUnit**.

## How a price is calculated

This is the quote for the bookshelf in [`examples/bookshelf.json`](examples/bookshelf.json):

| Line | Calculation | Cost |
|---|---|---|
| Laminated board | 3.2 m² of parts + 15% waste = 3.68 m² × 15.528 | 57.14 |
| Edge band | 14 m × 0.60 | 8.40 |
| Screws | 24 × 0.50 | 12.00 |
| Labour | 3 h × 10 | 30.00 |
| **Total cost** | | **107.54** |
| **Sale price** | + 30% markup | **139.80** |

- The price per m² is the price of a sheet divided by its area.
- Every line is rounded to two decimals first, so the lines always add up to the total.
- A saved quote keeps its own copy of names and prices. Changing or deleting a material later does not change it.

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From the repository root:

```
dotnet run --project FurnitureCostApi
```

Open <http://localhost:5080/swagger>. The first start creates the SQLite database and adds three sample materials.

To create the quote above, use `curl.exe` instead of `curl` in Windows PowerShell:

```
curl -H "Content-Type: application/json" -d "@examples/bookshelf.json" http://localhost:5080/api/quotes
```

## API

| Endpoint | Purpose |
|---|---|
| `GET /api/materials` | List materials |
| `GET /api/materials/{id}` | Get one material |
| `POST /api/materials` | Add a sheet, edge band or hardware |
| `PUT /api/materials/{id}` | Change a material |
| `DELETE /api/materials/{id}` | Delete a material |
| `POST /api/quotes` | Calculate and save a quote |
| `GET /api/quotes?page=1&pageSize=20` | List quotes, newest first |
| `GET /api/quotes/{id}` | Get a quote with its cost lines |

Invalid requests return `400` with the errors listed by field. For example, a part must fit on one sheet, and a screw cannot be used as a sheet material.

## Project structure

| Folder | Content |
|---|---|
| `Controllers` | HTTP endpoints |
| `Contracts` | Request and response types |
| `Validators` | FluentValidation rules and the `400` response |
| `Services` | `QuoteCalculator` does the arithmetic, `QuoteService` checks materials and saves quotes |
| `Data`, `Models` | EF Core context, migrations and entities |

## Tests

```
dotnet test
```

Unit tests check the calculation against figures worked out by hand. API tests send real HTTP requests to the app, each on its own in-memory SQLite database.

## Known limitations

- Sheet use is estimated from the total area. The API does not plan how to cut the sheets, so the real number of sheets can be higher.
- There is no authentication, so it is meant for local use.
- Prices have no currency.

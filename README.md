# Furniture Cost API

[![Tests](https://github.com/royalabulov/FurnitureCostApi/actions/workflows/tests.yml/badge.svg?branch=master)](https://github.com/royalabulov/FurnitureCostApi/actions/workflows/tests.yml)

A production planning API for a furniture workshop. You give it the outer size of a cabinet, and it works out:

1. **the parts**, taking the board thickness, door gaps and back panel into account
2. **a cutting plan** that fits the parts on as few sheets as it can find, with a drawing of every sheet
3. **the cost and sale price**, based on the sheets that are really needed

Built with **ASP.NET Core 10**, **EF Core**, **PostgreSQL**, **Docker**, **FluentValidation** and **xUnit**.

![Cutting plan of one sheet](docs/cutting-plan.svg)

*Sheet 1 of the order in [`examples/bedroom.json`](examples/bedroom.json), as drawn by the API. The hatched area is waste.*

## Getting started

You need [Docker](https://www.docker.com/products/docker-desktop/). From the repository root:

```
docker compose up --build
```

Open <http://localhost:5080/swagger>. The first start creates the database and adds four sample materials.

To plan the bedroom above, use `curl.exe` instead of `curl` in Windows PowerShell:

```
curl -H "Content-Type: application/json" -d "@examples/bedroom.json" http://localhost:5080/api/plans
```

The answer comes back at once with the status `Queued`. A second or two later the plan is ready at <http://localhost:5080/api/plans/1>, and its first drawing at <http://localhost:5080/api/plans/1/sheets/1>.

To run the API from the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) instead, start only the database in Docker:

```
docker compose up --detach db
dotnet run --project FurnitureCostApi
```

## How it works

### From cabinet to parts

The parts of a 1000 × 2000 × 600 mm wardrobe with 3 shelves, 2 doors, 16 mm boards and a 4 mm back:

| Part | Size in mm | Pieces | Why |
|---|---|---|---|
| Side | 580 × 2000 | 2 | 600 − 16 door − 4 back |
| Top/bottom | 580 × 968 | 2 | between the sides: 1000 − 2 × 16 |
| Shelf | 560 × 966 | 3 | 20 behind the doors for the hinges, 1 play at each end |
| Door | 496 × 1996 | 2 | half the width, 2 gap on every side |
| Back | 996 × 1996 | 1 | 2 in from every edge |

### From parts to sheets

A panel saw can only cut from one edge of a piece to the other. The planner follows this rule, and also counts the width of the saw cut, trims the edges of a new sheet and never turns a part of a board that has a grain.

It builds a layout by placing one part after another in the free rectangle that suits it best, then splitting what is left of that rectangle with one straight cut. The result depends on the order of the parts. So the planner starts with sensible orders, such as largest first, then keeps making small changes to the best one and tries 5,000 layouts for each material.

For 60 random orders of cabinets, this needed fewer sheets than taking the first layout:

| Board | First layout | Best of 5,000 | Saved |
|---|---|---|---|
| With a grain | 445 sheets | 420 sheets | 5.6% |
| Without a grain | 436 sheets | 399 sheets | 8.5% |

### In the background

A small order takes less than a second, but one with hundreds of parts can take much longer. That is why a request only puts the plan in a queue, and workers inside the API calculate it.

- The queue is the `Plans` table in PostgreSQL. Workers take plans with `FOR UPDATE SKIP LOCKED`, so two of them never get the same one, even with several instances of the API.
- A worker leases a plan for 30 seconds and keeps extending the lease. If the server crashes, the lease runs out and another worker starts the plan again. The old worker can no longer save anything.
- When the server is stopped normally, its plans go back to the queue at once.
- A plan can be cancelled while it is waiting or being calculated.

A plan keeps its own copy of the materials, so changing a price later does not change it.

## API

| Endpoint | Purpose |
|---|---|
| `POST /api/plans` | Queue a plan made of cabinets, single parts or both. Returns `202` |
| `GET /api/plans/{id}` | Status, parts, sheets, cost lines and prices |
| `GET /api/plans/{id}/sheets/{number}` | Drawing of one sheet as SVG |
| `POST /api/plans/{id}/cancel` | Cancel a plan that has not finished |
| `GET /api/plans?page=1&pageSize=20` | List plans, newest first |
| `GET /api/materials`, `GET /api/materials/{id}` | Read materials |
| `POST /api/materials` | Add a sheet, edge band or hardware |
| `PUT /api/materials/{id}`, `DELETE /api/materials/{id}` | Change or delete a material |

Invalid requests return `400` with the errors listed by field. For example, a part must fit on one sheet, and a cabinet must be large enough for its shelves.

## Project structure

| Folder | Content |
|---|---|
| `Planning` | Cabinet construction, cutting plans, costs and drawings. No database or HTTP |
| `Services` | `PlanService` checks and saves requests, `PlanQueue` hands out plans, `PlanWorker` calculates them |
| `Controllers`, `Contracts`, `Validators` | HTTP endpoints, request and response types, FluentValidation rules |
| `Data`, `Models` | EF Core context, migrations and entities |

## Tests

```
dotnet test
```

The API and queue tests run against a real PostgreSQL that [Testcontainers](https://dotnet.testcontainers.org/) starts, so Docker must be running.

- 5,000 random orders are planned, and a separate check makes sure that every sheet can really be cut: no part is missing, overlaps another or leaves the sheet, and the parts can be separated with edge-to-edge cuts.
- Cabinet parts and prices are compared with figures worked out by hand.
- Queue tests cover workers that ask at the same time, a worker that disappears, cancelling, and a server that stops in the middle of a plan.

GitHub Actions also starts the Docker Compose setup and plans the bedroom example with it.

## Known limitations

- The planner searches for a good layout. It does not prove that no better one exists.
- It does not limit how often a sheet has to be turned on the saw.
- Edge band thickness is not subtracted from the parts. With 0.4 mm band this makes them slightly larger.
- There is no authentication, so it is meant for local use.
- Prices have no currency.

# Blazor UI Test Design: Radzen vs MudBlazor

The same business screens built twice, once with **[Radzen Blazor](https://blazor.radzen.com/)** and once with **[MudBlazor](https://mudblazor.com/)**. The goal is to compare two free, MIT-licensed component suites as replacements for a commercial suite such as DevExpress.

Both apps are Blazor WebAssembly (standalone, .NET 9) and read live data from [dummyjson.com](https://dummyjson.com). A shared class library holds the models, the API client, the dashboard calculations and the Excel export, so the two UIs show the same numbers.

| Radzen | MudBlazor |
|---|---|
| ![Radzen dashboard](docs/screenshots/radzen-dashboard.png) | ![MudBlazor dashboard](docs/screenshots/mudblazor-dashboard.png) |
| ![Radzen products grid](docs/screenshots/radzen-products.png) | ![MudBlazor products grid](docs/screenshots/mudblazor-products.png) |
| ![Radzen carts with nested grid](docs/screenshots/radzen-carts.png) | ![MudBlazor carts with nested grid](docs/screenshots/mudblazor-carts.png) |
| ![Radzen recipe cards](docs/screenshots/radzen-recipes.png) | ![MudBlazor recipe cards](docs/screenshots/mudblazor-recipes.png) |

## What each app contains

| Page | What it tests |
|---|---|
| **Home** | Dashboard: 6 endpoints loaded in parallel, KPI cards, bar/line/donut charts, a gauge, top-5 lists, and a category filter with a rating slider. The data is cached; **Reload** fetches it again. |
| **Products** | Server-side paging, sorting and search. Edit dialog with validation. Icons in cells: stock compared with the minimum order quantity, star ratings, discount tags and a status dot. Column picker, Actions column frozen on the right, **Excel export** of every row that matches the search. |
| **Products (inline edit)** | Editing inside the grid: Radzen single/multiple row edit with insert, MudBlazor inline and cell edit. |
| **Products (filter & group)** | Column filters in every mode each library offers, grouping (drag to group panel, buttons, nested groups) and group footers. **Excel export** of the filtered rows. |
| **Users** | Master-detail rows: expand a user to see address, company and personal details. Server-side paging, sorting and search. |
| **Carts** | A grid inside a grid: each cart expands to its product lines. Footer totals over all 208 carts. **Excel export** with two sheets (Carts and Lines). |
| **Recipes** | Card view and table view, filters (cuisine, difficulty, meal type), and a dialog with ingredients and steps. |

Both apps also have dark mode and a mini sidebar that collapses to icons.

## Findings so far

These come from building the same screens in both libraries and measuring them in the browser.

| Topic | Radzen | MudBlazor |
|---|---|---|
| Grid density | Compact by default, fits many columns | Roomier by default; needed smaller cell padding and fixed column widths to fit the same 11 columns at 1600 px |
| Footer aggregates | Footer templates can use every filtered row (`grid.View`) | Built-in `AggregateDefinition` covers only the rows on the current page |
| Card / data list with paging | `RadzenDataList` has paging built in | No paged data-list component; built with `MudGrid` + `MudPagination` |
| Mini (icon-only) sidebar | Not built in; done with sidebar width + CSS | Built in (`DrawerVariant.Mini`) |
| Charts when the layout resizes | Charts redraw on every resize: 64 redraws during 4 sidebar toggles, frames up to about 300 ms on the dashboard | Charts scale without visible stutter |
| Theme CSS | `<RadzenTheme>` adds the stylesheet only after the app starts; add it to `index.html` too, or the page flashes unstyled for about 2 s | Stylesheet in `index.html` from the start |
| Excel export in WebAssembly | Built-in export needs a server controller | No export component |

Neither suite exports to Excel in standalone WebAssembly, so both apps use the same [ClosedXML](https://github.com/ClosedXML/ClosedXML) code in the shared library. It adds about 1.55 MB (Brotli) to a Release download of about 6.03 MB.

## Project structure

```
BlazorUITestDesign.sln
├── BlazorUITestDesign/            Shared class library
│   ├── Models/                    Product, UserDetail, Cart, Recipe, dashboard models
│   └── Services/                  DummyJsonClient, DashboardService, ExcelExporter (ClosedXML)
├── BlazorUITestDesign.Radzen/     Radzen app (port 5240)
├── BlazorUITestDesign.MudBlazor/  MudBlazor app (port 5140)
└── docs/screenshots/
```

## Running it

Requirements: the .NET SDK 10 (tested with 10.0.400). The apps target `net9.0`, but SDK 9.0.317 fails to compile the MudBlazor project (see *Notes*).

```bash
git clone https://github.com/aybsm/BlazorUITestDesign.git
cd BlazorUITestDesign

# Radzen app: http://localhost:5240
dotnet run --project BlazorUITestDesign.Radzen --launch-profile http

# MudBlazor app: http://localhost:5140
dotnet run --project BlazorUITestDesign.MudBlazor --launch-profile http
```

For development on Windows, each app folder has a `watch.cmd` that runs `dotnet watch --no-hot-reload run`: the app restarts on every file change, without hot reload. Setting `hotReloadEnabled` in `launchSettings.json` is ignored by `dotnet watch`, so the flag is passed on the command line.

## Notes

- **dummyjson writes are simulated.** Add, edit and delete return success but change nothing on the server, so a saved row looks unchanged after a reload.
- **Only harmless user fields are requested.** The dummyjson users endpoint also returns fake passwords, SSNs, bank cards and IP addresses. Every users request here uses `select=` with name, contact, address and company fields only.
- **Namespace clash.** The project namespaces `BlazorUITestDesign.Radzen` and `BlazorUITestDesign.MudBlazor` contain the library names, so `_Imports.razor` uses `global::Radzen` and `global::MudBlazor`. For MudBlazor's `<ChildRowContent>` the Razor generator still emits `MudBlazor.CellContext<T>` without `global::`, which does not compile. The detail templates are therefore declared in `@code` as `RenderFragment<CellContext<T>>` and passed with `ChildRowContent="@..."`.

## Third-party libraries

| Package | Version | License |
|---|---|---|
| Radzen.Blazor | 13.8.1 | MIT |
| MudBlazor | 9.16.0 | MIT |
| ClosedXML (and its dependencies) | 0.105.1 | MIT; SixLabors.Fonts 1.0.0 is Apache-2.0 |

Data: [dummyjson.com](https://dummyjson.com), a free fake REST API.

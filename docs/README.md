# EntitleForge documentation

The source of the documentation site, built with [DocFX](https://dotnet.github.io/docfx/). This file is not part of the site.

## Preview it

On your Windows PC, in PowerShell, from the repository root:

```powershell
dotnet tool restore
dotnet docfx docs/docfx.json --serve
```

Then open <http://localhost:8080>. After an edit, stop it with Ctrl+C and run the second command again.

To treat broken links as errors, which is useful before publishing:

```powershell
dotnet docfx docs/docfx.json --warningsAsErrors
```

## What is where

| Path | Contents |
| --- | --- |
| `index.md` | The home page |
| `guides/`, `examples/` | Hand-written pages, one Markdown file each |
| `api/index.md` | The introduction to the API reference |
| `api/*.yml` | Generated from the XML comments in `src/`; not in git |
| `template/public/main.css` | The colours, matching the Admin app's `wwwroot/app.css` |
| `template/public/main.js` | The GitHub link and Razor code highlighting |
| `_site/` | The finished site; not in git |

The logo and icon come from the repository's `assets/` folder.

## Add a page

1. Create a Markdown file in `guides/` or `examples/`, starting with a `# Title`.
2. Add it to the `toc.yml` in the same folder.

Link to a type or member with its full name, and the build checks that it exists:

```markdown
[`LicenseService`](xref:EntitleForge.Hosting.LicenseService)
[`ActivateAsync`](xref:EntitleForge.Hosting.LicenseService.ActivateAsync*)
```

Notes use `> [!NOTE]`, `> [!TIP]`, `> [!IMPORTANT]`, `> [!WARNING]` or `> [!CAUTION]` on the first line of a quote.

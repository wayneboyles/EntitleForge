# EntitleForge website

The source of <https://www.entitleforge.com>: the product overview, guides, examples, server guide and API reference. It is built with
[Astro](https://astro.build/) and [Starlight](https://starlight.astro.build/) into plain files, so the web server needs neither Node nor .NET.

## Preview it

You need Node 22.23.4 or later and the .NET 11 SDK. On your PC, from the repository root:

```powershell
cd public
npm install
npm run dev
```

Then open <http://localhost:4321>. Edited pages reload by themselves. Search only works in the finished site.

## Build it

```powershell
npm run build
npm run preview
```

`build` makes the finished site in `dist` and checks every link in it. `preview` shows it, with search.

## What is where

| Path | Contents |
| --- | --- |
| `src/pages/index.astro` | The overview page |
| `src/content/docs/guides/`, `examples/` | Hand-written pages, one Markdown file each |
| `src/styles/theme.css` | The colours |
| `src/navigation.ts` | The sections in the header and on the overview page |
| `astro.config.mjs` | Settings, and the order of pages in the sidebar |
| `static/` | Files that are copied as they are |
| `scripts/generate.mjs` | Makes the pages that come from elsewhere in the repository |

These pages are generated and not in git. Change their source instead, then run `npm run generate`:

| Page | Source |
| --- | --- |
| API reference | The XML comments in `../src`, read by DocFX. Only `api/index.md` is hand-written |
| Server guide | `../deployment/README.md` |
| Changelog | `../CHANGELOG.md` |

## Add a page

1. Create a Markdown file in `src/content/docs/guides/` or `examples/`. Start it with a `title` and a `description`, like the others.
2. Add it to `sidebar` in `astro.config.mjs`.

The pages are ordinary GitHub Markdown. Link to another page with its file name, and to a type or member with its full name. The build
stops when either doesn't exist:

```markdown
[Configuration](configuration.md)
[`LicenseService`](xref:EntitleForge.Hosting.LicenseService)
[`ActivateAsync`](xref:EntitleForge.Hosting.LicenseService.ActivateAsync*)
```

`*` stands for any overload. Notes use `> [!NOTE]`, `> [!TIP]`, `> [!IMPORTANT]`, `> [!WARNING]` or `> [!CAUTION]` on the first line of a quote.

## Host it

On your PC, in PowerShell 7.4 or later, from the repository root:

```powershell
.\scripts\deploy-website.ps1 -Server you@your-server
```

It builds the site, stops if anything fails, sends it over SSH, and deletes pages that no longer exist. The folder on the server is
`/var/www/entitleforge`, unless you pass another with `-Path`.

### Set up the server once

Create the folder, owned by the account you sign in with:

```bash
sudo mkdir -p /var/www/entitleforge && sudo chown $USER: /var/www/entitleforge
```

Then point the web server at it. With nginx, for example:

```nginx
server {
    listen 80;
    listen [::]:80;
    server_name www.entitleforge.com;
    root /var/www/entitleforge;

    # Behind a proxy, such as Cloudflare, nginx doesn't know the visitor's own address and scheme.
    absolute_redirect off;
    error_page 404 /404.html;

    location / {
        try_files $uri $uri/ =404;
        add_header Cache-Control "no-cache";
    }

    # The names of these files change with their contents.
    location /_astro/ {
        add_header Cache-Control "public, max-age=31536000, immutable";
    }
}
```

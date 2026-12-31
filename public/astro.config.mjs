import { satteri } from '@astrojs/markdown-satteri';
import starlight from '@astrojs/starlight';
import { defineConfig } from 'astro/config';
import fs from 'node:fs';
import { githubMarkdown } from './src/markdown/github-markdown.mjs';

const apiSidebar = new URL('./.generated/api-sidebar.json', import.meta.url);
if (!fs.existsSync(apiSidebar)) {
	throw new Error('The API reference has not been generated. Run "npm run generate" first.');
}

export default defineConfig({
	site: 'https://www.entitleforge.com',
	trailingSlash: 'always',
	// This folder is already called "public", which is Astro's default name for these files.
	publicDir: './static',
	markdown: {
		processor: satteri({ mdastPlugins: [githubMarkdown] }),
	},
	integrations: [
		starlight({
			title: 'EntitleForge',
			description: 'Licensing for ASP.NET Core and Blazor apps.',
			favicon: '/favicon.svg',
			routeMiddleware: './src/route-data.ts',
			customCss: ['./src/styles/theme.css'],
			components: {
				Footer: './src/components/Footer.astro',
				Header: './src/components/Header.astro',
				PageTitle: './src/components/PageTitle.astro',
				Sidebar: './src/components/Sidebar.astro',
				SiteTitle: './src/components/SiteTitle.astro',
			},
			social: [{ icon: 'github', label: 'GitHub', href: 'https://github.com/wayneboyles/EntitleForge' }],
			editLink: { baseUrl: 'https://github.com/wayneboyles/EntitleForge/edit/main/public/' },
			expressiveCode: {
				// There is no highlighting for Caddyfiles; nginx's is close enough.
				shiki: { langAlias: { caddyfile: 'nginx' } },
			},
			sidebar: [
				{
					label: 'Guides',
					items: [
						'guides/getting-started',
						'guides/how-it-works',
						'guides/gate-features',
						'guides/limits',
						'guides/product-license-file',
						'guides/online-checks',
						'guides/configuration',
						'guides/storage-and-machine-ids',
						'guides/license-statuses',
					],
				},
				{
					label: 'Examples',
					items: [
						'examples/blazor-router',
						'examples/license-page',
						'examples/minimal-api',
						'examples/worker-service',
						'examples/testing',
					],
				},
				{
					label: 'Server',
					items: [{ label: 'Install and run', slug: 'server' }, 'changelog'],
				},
				{
					label: 'API reference',
					collapsed: true,
					items: [{ label: 'Overview', slug: 'api' }, ...JSON.parse(fs.readFileSync(apiSidebar, 'utf8'))],
				},
			],
		}),
	],
});

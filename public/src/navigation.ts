/** The main sections of the website, for the header and the overview page. */
export const sections = [
	{ label: 'Guides', href: '/guides/getting-started/', prefix: '/guides/', icon: 'book', text: 'Add licensing to your app step by step, then gate features and choose how licenses are checked.' },
	{ label: 'Examples', href: '/examples/blazor-router/', prefix: '/examples/', icon: 'code', text: 'Complete code to copy: a Blazor router, a license page, a minimal API, a worker service and tests.' },
	{ label: 'Server', href: '/server/', prefix: '/server/', icon: 'server', text: 'Install EntitleForge on Windows, Linux or Docker, put it behind HTTPS and back it up.' },
	{ label: 'API', href: '/api/', prefix: '/api/', icon: 'api', text: 'Every public type and member of the .NET libraries, generated from the source code.' },
] as const;

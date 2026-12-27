import { defineRouteMiddleware, type StarlightRouteData } from '@astrojs/starlight/route-data';

type SidebarEntry = StarlightRouteData['sidebar'][number];

const isCurrent = (entry: SidebarEntry): boolean =>
	entry.type === 'link' ? entry.isCurrent : entry.entries.some(isCurrent);

/** Shows only the current section in the sidebar, such as the guides. The header has links to the others. */
export const onRequest = defineRouteMiddleware((context) => {
	const route = context.locals.starlightRoute;
	const section = route.sidebar.find(isCurrent);
	if (section?.type === 'group') {
		route.sidebar = [{ ...section, collapsed: false }];
	}
});

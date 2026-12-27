// Lets the guides use Markdown that also reads well on GitHub:
//   > [!NOTE]                         becomes one of Starlight's note boxes
//   [text](../examples/testing.md)    becomes a link to that page of the website
//   [text](xref:EntitleForge.Keys)    becomes a link into the API reference
// A link to a page, type or member that doesn't exist stops the build.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { findXref, loadXrefs } from './xref.mjs';

const docsFolder = fileURLToPath(new URL('../content/docs/', import.meta.url));

// GitHub has five kinds of note, Starlight four.
const variants = { NOTE: 'note', TIP: 'tip', IMPORTANT: 'note', WARNING: 'caution', CAUTION: 'danger' };
const titles = { IMPORTANT: 'Important', WARNING: 'Warning' };

/** The plugin, for the mdastPlugins of Astro's Markdown processor. */
export const githubMarkdown = ({ fileURL }) => {
	const file = fileURL ? fileURLToPath(fileURL) : undefined;

	return {
		name: 'github-markdown',

		link(node, ctx) {
			const url = resolve(node.url, file);
			if (url !== node.url) {
				ctx.setProperty(node, 'url', url);
			}
		},

		blockquote(node, ctx) {
			const [first, ...rest] = node.children;
			const text = first?.type === 'paragraph' ? first.children[0] : undefined;
			const match = text?.type === 'text' ? /^\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*/.exec(text.value) : null;
			if (!match) {
				return;
			}

			const kind = match[1];
			const remaining = text.value.slice(match[0].length);
			const body = [...(remaining ? [{ type: 'text', value: remaining }] : []), ...first.children.slice(1)];
			const label = titles[kind]
				? [{ type: 'paragraph', data: { directiveLabel: true }, children: [{ type: 'text', value: titles[kind] }] }]
				: [];
			ctx.replaceNode(node, {
				type: 'containerDirective',
				name: variants[kind],
				attributes: {},
				children: [...label, ...(body.length ? [{ type: 'paragraph', children: body }] : []), ...rest],
			});
		},
	};
};

function resolve(url, file) {
	if (url.startsWith('xref:')) {
		const target = findXref(decodeURIComponent(url.slice(5)), loadXrefs());
		if (!target) {
			throw new Error(`${file}: there is no public type or member "${url.slice(5)}".`);
		}
		return target;
	}

	const match = /^(?![a-z][a-z0-9+.-]*:|\/)([^#]+\.md)(#.*)?$/i.exec(url);
	if (!match || !file) {
		return url;
	}

	const target = path.resolve(path.dirname(file), match[1]);
	const page = path.relative(docsFolder, target);
	if (page.startsWith('..') || !fs.existsSync(target)) {
		throw new Error(`${file}: there is no page "${match[1]}".`);
	}
	const route = page.replaceAll('\\', '/').replace(/(^|\/)index\.md$/, '$1').replace(/\.md$/, '/');
	return `/${route}${match[2] ?? ''}`;
}

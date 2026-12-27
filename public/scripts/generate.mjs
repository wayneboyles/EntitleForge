// Makes the parts of the website that come from elsewhere in the repository:
//   - the API reference, from the XML comments in ../src (DocFX reads them)
//   - the server guide, from ../deployment/README.md
//   - the changelog, from ../CHANGELOG.md
//   - the icon, from ../assets
// Nothing it writes is in git. Needs the .NET SDK.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import GithubSlugger from 'github-slugger';
import { parse } from 'yaml';
import { findXref, memberId, xrefFile } from '../src/markdown/xref.mjs';

const site = fileURLToPath(new URL('..', import.meta.url));
const repository = path.resolve(site, '..');
const generated = path.join(site, '.generated');
const docs = path.join(site, 'src/content/docs');
const api = path.join(docs, 'api');
const github = 'https://github.com/wayneboyles/EntitleForge/blob/main';

const read = (file) => fs.readFileSync(file, 'utf8').replaceAll('\r\n', '\n');
const write = (file, text) => {
	fs.mkdirSync(path.dirname(file), { recursive: true });
	fs.writeFileSync(file, text);
};
const page = (frontmatter, body) =>
	`---\n${Object.entries(frontmatter).map(([key, value]) => `${key}: ${JSON.stringify(value)}`).join('\n')}\neditUrl: false\n---\n\n${body.trim()}\n`;

generateApi();
copyServerGuide();
copyChangelog();
fs.mkdirSync(path.join(site, 'static'), { recursive: true });
fs.copyFileSync(path.join(repository, 'assets/icon.svg'), path.join(site, 'static/favicon.svg'));

function copyServerGuide() {
	const [, body] = splitTitle(read(path.join(repository, 'deployment/README.md')));
	write(path.join(docs, 'server.md'), page(
		{ title: 'Run EntitleForge on a server', description: 'Install, update, secure and back up EntitleForge on Windows, Linux or Docker.' },
		body
			.replaceAll('](#running-entitleforge-on-a-server)', '](#_top)')
			.replace(/\]\((?![a-z]+:|#|\/)([^)]+)\)/g, `](${github}/deployment/$1)`)));
}

function copyChangelog() {
	const [, body] = splitTitle(read(path.join(repository, 'CHANGELOG.md')));
	write(path.join(docs, 'changelog.md'), page(
		{ title: 'Changelog', description: 'What changed in each version of EntitleForge.' },
		body
			// Leave out "Unreleased" while there is nothing under it.
			.replace(/^## \[Unreleased\]\n+(?=## )/m, '')
			.replace(/^## \[([^\]]+)\]/gm, '## $1')));
}

function splitTitle(text) {
	const match = /^# (.+)\n/.exec(text);
	if (!match) {
		throw new Error('Expected a file that starts with a "# Title".');
	}
	return [match[1], text.slice(match[0].length)];
}

function generateApi() {
	const source = path.join(generated, 'docfx');
	fs.rmSync(source, { recursive: true, force: true });
	execFileSync('dotnet', ['tool', 'restore'], { cwd: repository, stdio: ['ignore', 'ignore', 'inherit'] });
	execFileSync('dotnet', ['docfx', 'metadata', path.join(site, 'docfx.json'), '--warningsAsErrors'], { cwd: repository, stdio: 'inherit' });

	// First every page's headings, because links point at them. Then the pages.
	const namespaces = readContents(path.join(source, 'toc.yml'));
	const names = namespaces.flatMap((n) => [n, ...n.types]);
	const pages = names.map((entry) => parsePage(entry, read(path.join(source, entry.file))));
	const xrefs = Object.assign({}, ...pages.map((p) => p.ids));
	const routes = Object.fromEntries(names.map((entry) => [entry.file, entry.route]));

	for (const entry of fs.readdirSync(api)) {
		if (entry !== 'index.md') {
			fs.rmSync(path.join(api, entry), { recursive: true });
		}
	}
	for (const p of pages) {
		write(path.join(docs, p.entry.output), renderPage(p, { xrefs, routes }));
	}
	write(fileURLToPath(xrefFile), JSON.stringify(xrefs, null, '\t'));
	write(path.join(generated, 'api-sidebar.json'), JSON.stringify(namespaces.map((n) => ({
		label: n.name.replace(/^EntitleForge\./, ''),
		collapsed: true,
		items: [
			{ label: 'Overview', link: n.route },
			...n.types.map((t) => ({ label: t.name, link: t.route })),
		],
	})), null, '\t'));
	console.log(`Generated ${pages.length} API pages.`);
}

/** Reads the namespaces and their types from DocFX's table of contents. */
function readContents(file) {
	return parse(read(file)).map((ns) => {
		const folder = ns.name.toLowerCase().split('.').slice(1).join('/');
		let kind = '';
		const types = [];
		for (const item of ns.items) {
			if (item.href) {
				const slug = item.href.slice(ns.name.length + 1, -'.md'.length).toLowerCase().replace(/[^a-z0-9]+/g, '-');
				types.push({ name: item.name, kind, file: item.href, route: `/api/${folder}/${slug}/`, output: `api/${folder}/${slug}.md` });
			} else {
				kind = item.name; // "Classes", "Enums"…: a heading for the items after it
			}
		}
		return { name: ns.name, kind: 'Namespace', file: ns.href, types, route: `/api/${folder}/`, output: `api/${folder}/index.md` };
	});
}

/** Splits one of DocFX's pages into its introduction, sections and members, and decides the address of each. */
function parsePage(entry, text) {
	const uid = entry.file.slice(0, -'.md'.length);
	const result = { entry, uid, sections: [], ids: { [memberId(uid)]: entry.route } };
	const [intro, ...sections] = splitOutsideCode(text.replace(/^# .*\n/, ''), entry.kind === 'Namespace' ? /^### (.+)$/ : /^## (.+)$/);
	result.intro = intro.body;

	const slugger = new GithubSlugger();
	for (const section of sections) {
		const [before, ...members] = splitOutsideCode(section.body, /^### <a id="([^"]+)"><\/a> (.+)$/);
		const heading = { title: section.match[1], body: before.body, slug: slugger.slug(section.match[1]), members: [] };
		const short = members.map((m) => plainText(m.match[2]).replace(/[<(].*$/s, ''));
		members.forEach((member, i) => {
			// The full signature is right below the heading, so the parameters are only needed to tell overloads apart.
			const full = plainText(member.match[2]);
			const overloaded = short.filter((name) => name === short[i]).length > 1;
			const title = !full.includes('(') ? short[i] : overloaded ? full.replace(/<[^(]*>(?=\()/, '') : `${short[i]}()`;
			const slug = slugger.slug(title);
			heading.members.push({ title, body: member.body, slug });
			result.ids[member.match[1]] = `${entry.route}#${slug}`;
		});
		if (!members.length && heading.title === 'Fields') {
			// An enum's values.
			for (const [, name] of heading.body.matchAll(/^`(\w+) = [^`]+`/gm)) {
				result.ids[memberId(`${uid}.${name}`)] = `${entry.route}#${heading.slug}`;
			}
		}
		result.sections.push(heading);
	}
	return result;
}

function renderPage({ entry, uid, intro, sections }, links) {
	const isNamespace = entry.kind === 'Namespace';
	const isEnum = entry.kind === 'Enums';
	const kind = { Classes: 'class', Structs: 'struct', Interfaces: 'interface', Enums: 'enum', Delegates: 'delegate' }[entry.kind];
	if (!isNamespace && !kind) {
		throw new Error(`Unknown kind of type "${entry.kind}" for ${uid}.`);
	}

	const assembly = /^Assembly: (.+?)\.dll\s*$/m.exec(intro)?.[1];
	const text = intro.replace(/^Namespace: .*\n/m, '').replace(/^Assembly: .*\n/m, '');
	const summary = plainText(convert(text.split('```')[0], links, uid)).replace(/\s+/g, ' ').trim();
	const body = [];
	if (!isNamespace) {
		const ns = uid.slice(0, uid.lastIndexOf('.'));
		body.push(`Namespace [${ns}](${links.routes[`${ns}.md`]}) · Package \`${assembly}\``);
	}
	body.push(renderDetails(text, links, uid));

	for (const section of sections) {
		body.push(`## ${section.title}`);
		if (isNamespace) {
			body.push(renderTable(['Name', 'Description'], section.body, /^ (\[.+?\]\(.+?\))$/, links, uid));
		} else if (isEnum && section.title === 'Fields') {
			body.push(renderTable(['Name', 'Value', 'Description'], section.body, /^`(\w+) = ([^`]+)` *$/, links, uid));
		} else {
			body.push(renderDetails(section.body, links, uid));
		}
		for (const member of section.members) {
			body.push(`### ${escape(member.title)}`, renderDetails(member.body, links, uid));
		}
	}

	return page({
		title: isNamespace ? `${entry.name} namespace` : `${entry.name} ${kind}`,
		description: summary || `The types in ${entry.name}.`,
	}, body.filter(Boolean).join('\n\n'));
}

/** A type's or member's text and signature, with its parameters, exceptions and so on as compact lists. */
function renderDetails(text, links, uid) {
	const [first, ...parts] = splitOutsideCode(text, /^#### (.+)$/);
	const result = [convert(first.body, links, uid).trim()];
	for (const { match: [, title], body } of parts) {
		switch (title) {
			// The signature already shows these, and the rest are object's own members.
			case 'Inheritance': case 'Implements': case 'Inherited Members': case 'Extension Methods':
				break;
			case 'Parameters': case 'Type Parameters': case 'Exceptions':
				result.push(`**${title}**`, readEntries(body, /^(`[^`]+`.*|\s?\[.+)$/)
					.map(({ match, description }) => `- ${convert(match[1], links, uid).trim()}${description ? `: ${convert(description, links, uid)}` : ''}`)
					.join('\n'));
				break;
			case 'Property Value': case 'Field Value': case 'Event Type': case 'Returns': {
				const [type, ...description] = body.trim().split(/\n{2,}/);
				const about = convert(description.join(' '), links, uid).trim();
				result.push(`**${title === 'Returns' ? 'Returns' : 'Type'}** ${convert(type, links, uid).trim()}${about ? `: ${about}` : ''}`);
				break;
			}
			case 'Remarks': case 'Examples':
				result.push(`**${title}**`, convert(body, links, uid).trim());
				break;
			default:
				throw new Error(`${uid}: DocFX wrote a section this script doesn't know: "${title}".`);
		}
	}
	return result.filter(Boolean).join('\n\n');
}

function renderTable(headers, text, pattern, links, uid) {
	const cell = (value) => convert(value, links, uid).trim().replace(/\s*\n\s*/g, ' ').replaceAll('|', '\\|');
	const rows = readEntries(text, pattern).map(({ match, description }) => {
		const [name, ...others] = match.slice(1);
		return [name.startsWith('[') ? cell(name) : `\`${name}\``, ...others, cell(description)];
	});
	if (!rows.length) {
		throw new Error(`${uid}: found no rows for the table ${headers.join(', ')}.`);
	}
	return [headers, headers.map(() => '---'), ...rows].map((row) => `| ${row.join(' | ')} |`).join('\n');
}

/** Reads a list that DocFX writes as a line for the item, then paragraphs about it. */
function readEntries(text, pattern) {
	const entries = [];
	for (const line of text.split('\n')) {
		const match = pattern.exec(line);
		if (match) {
			entries.push({ match, lines: [] });
		} else if (entries.length) {
			entries.at(-1).lines.push(line);
		} else if (line.trim()) {
			throw new Error(`Unexpected text in the API reference: "${line}".`);
		}
	}
	return entries.map(({ match, lines }) => ({ match, description: lines.join('\n').trim().replace(/\s*\n\s*/g, ' ') }));
}

/** Turns DocFX's links and inline HTML into plain Markdown. Leaves code blocks alone. */
function convert(text, { xrefs, routes }, uid) {
	return text
		.replace(/<pre><code class="lang-(\w+)">([\s\S]*?)<\/code><\/pre>/g, (_, language, code) =>
			`\`\`\`${/^ *\d/.test(code) ? 'text' : language}\n${unescapeHtml(code)}\n\`\`\``)
		.split(/(^```[\s\S]*?^```$)/m)
		.map((part, i) => i % 2 ? part : part
			.replace(/<code(?: class="paramref")?>([\s\S]*?)<\/code>/g, (_, code) => `\`${unescapeHtml(code)}\``)
			.replace(/<xref href="([^"]+)"[^>]*><\/xref>/g, (_, href) => link(decodeURIComponent(unescapeHtml(href)), xrefs, uid))
			.replace(/\]\(([\w.-]+\.md)\)/g, (_, file) => {
				if (!routes[file]) {
					throw new Error(`${uid}: links to the missing page ${file}.`);
				}
				return `](${routes[file]})`;
			})
			// Generic types: a "<" would start an HTML tag.
			.replace(/<(?!https?:)/g, '&lt;'))
		.join('');
}

/** A link to a type or member, with a short name. */
function link(target, xrefs, uid) {
	const [name, ...parameters] = target.split('(');
	const parts = name.replace(/``?\d+/g, '').split('.');
	if (!target.startsWith('EntitleForge.')) {
		return `[\`${parts.at(-1)}\`](https://learn.microsoft.com/dotnet/api/${name.toLowerCase().replace(/``?(\d+)/g, '-$1')})`;
	}

	const url = findXref(target, xrefs);
	if (!url) {
		throw new Error(`${uid}: links to "${target}", which is not in the API reference.`);
	}
	const isMember = url.includes('#');
	const inThisType = name.startsWith(`${uid}.`);
	const label = parts.slice(isMember && !inThisType ? -2 : -1).join('.') + (parameters.length ? '()' : '');
	return `[\`${label}\`](${url})`;
}

/** Splits text at the lines that match, but not inside code blocks. The first part is what comes before the first match. */
function splitOutsideCode(text, pattern) {
	const parts = [{ match: null, lines: [] }];
	let inCode = false;
	for (const line of text.split('\n')) {
		inCode = line.startsWith('```') ? !inCode : inCode;
		const match = inCode ? null : pattern.exec(line);
		if (match) {
			parts.push({ match, lines: [] });
		} else {
			parts.at(-1).lines.push(line);
		}
	}
	return parts.map(({ match, lines }) => ({ match, body: lines.join('\n') }));
}

function plainText(markdown) {
	return unescapeHtml(markdown.replace(/\[([^\]]+)\]\([^)]+\)/g, '$1').replaceAll('`', '').replace(/\\([^\w\s])/g, '$1'));
}

function escape(text) {
	return text.replaceAll('<', '&lt;').replace(/([\\*_[\]])/g, '\\$1');
}

function unescapeHtml(text) {
	return text.replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&quot;', '"').replaceAll('&amp;', '&');
}

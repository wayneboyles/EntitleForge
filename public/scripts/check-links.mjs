// Checks the finished website in dist: every link and image inside the site must exist, and so must the heading a link
// points at. Links to other websites are not checked.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const dist = fileURLToPath(new URL('../dist/', import.meta.url));
const origin = 'https://www.entitleforge.com';

const files = fs.readdirSync(dist, { recursive: true }).map((file) => file.replaceAll('\\', '/'));
const existing = new Set(files);
const pages = new Map(files.filter((file) => file.endsWith('.html')).map((file) => {
	// Code examples can contain text that looks like a link, but only escaped, so matching tags is safe.
	const html = fs.readFileSync(path.join(dist, file), 'utf8');
	return [file, {
		ids: new Set([...html.matchAll(/\sid="([^"]+)"/g)].map((match) => match[1])),
		links: [...html.matchAll(/<(?:a|img|link|script)\b[^>]*?\s(?:href|src)="([^"]+)"/g)].map((match) => match[1].replaceAll('&amp;', '&')),
	}];
}));

if (!pages.has('index.html')) {
	throw new Error('There is no website in dist. Run "npm run build" first.');
}

const problems = [];
let count = 0;
for (const [file, { links }] of pages) {
	const address = new URL(file.replace(/(^|\/)index\.html$/, '$1'), `${origin}/`);
	for (const link of links) {
		const url = new URL(link, address);
		// The "not found" page names itself /404/, which is nothing to visit.
		if (url.origin !== origin || url.pathname === '/404/') {
			continue;
		}

		count++;
		const target = decodeURIComponent(url.pathname.slice(1));
		const targetFile = target === '' || target.endsWith('/') ? `${target}index.html` : target;
		if (!existing.has(targetFile)) {
			problems.push(`${file}: ${link} does not exist`);
		} else if (url.hash && !pages.get(targetFile)?.ids.has(decodeURIComponent(url.hash.slice(1)))) {
			problems.push(`${file}: ${link} has no such heading`);
		}
	}
}

if (problems.length) {
	console.error(`${problems.length} broken links:\n${[...new Set(problems)].join('\n')}`);
	process.exit(1);
}
console.log(`Checked ${count} links on ${pages.size} pages.`);

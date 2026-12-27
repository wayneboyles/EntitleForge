// Finds the page of a type or member of the EntitleForge libraries, from the list that scripts/generate.mjs writes.
import fs from 'node:fs';

/** The list of types and members, made by scripts/generate.mjs. */
export const xrefFile = new URL('../../.generated/xref.json', import.meta.url);

/** The id DocFX gives to a member: every character that isn't a letter or digit becomes "_". */
export const memberId = (uid) => uid.replace(/[^A-Za-z0-9]/g, '_');

/**
 * Finds the address of a type or member.
 * @param {string} uid Its full name, such as "EntitleForge.Hosting.LicenseService.Current". A "*" at the end means any overload.
 * @param {Record<string, string>} map Addresses by id.
 * @returns {string | undefined} The address, or undefined when there is no such type or member.
 */
export function findXref(uid, map) {
	const id = memberId(uid.replace(/\*$/, ''));
	return map[id] ?? (uid.endsWith('*') ? map[Object.keys(map).find((key) => key.startsWith(`${id}_`))] : undefined);
}

let cached;

/** The addresses by id. Throws when the site's generated files are missing. */
export function loadXrefs() {
	if (!cached) {
		if (!fs.existsSync(xrefFile)) {
			throw new Error('The API reference has not been generated. Run "npm run generate" first.');
		}
		cached = JSON.parse(fs.readFileSync(xrefFile, 'utf8'));
	}
	return cached;
}

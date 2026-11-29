// oxlint-disable no-console -- a CLI talks on stdout.
// oxlint-disable import/no-nodejs-modules -- a CLI script runs on Bun, not in the game.
// oxlint-disable no-await-in-loop -- the pictures are copied and drawn one at a time.

// The judging loop's steps around the judges (see the bwt-judging skill): `compose` deals a round's
// pictures into one folder per judge agent, their letters shuffled, `score` reads the agents'
// verdicts back into the looks' scores and the guards, and `sheets` draws the looks side by side
// for the user. Run through `mise judging:compose`, `mise judging:score` and `mise judging:sheets`,
// the round's name as the first argument. Tested in judging.test.ts.

import { createHash } from 'node:crypto';
import { copyFile, mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import path from 'node:path';
import process from 'node:process';
import { requireEnvironment } from './environment';

export const judges = ['engineer', 'player'] as const;

export type Judge = (typeof judges)[number];

/**
 * The most sites one judge agent is given: with more pictures, a judge loses the first ones it
 * opened before it writes about them.
 */
export const SITES_PER_AGENT = 3;

/**
 * How far under the baseline a look may score on a site, for either judge.
 */
export const MOST_DROP = 0.5;

/**
 * The name of a round's baseline, its first look: a round whose first look has another name, a
 * style's with no baseline, is all candidates.
 */
const BASELINE = 'baseline';

/**
 * The least share of a view's pixels a look changes against the baseline, on one lay at least, for
 * the judges to see it: under it they can only return noise.
 */
export const LEAST_CHANGE = 0.01;

const MOST_SCORE = 10;

const reads = ['clean', 'patched', 'cluttered'] as const;

const LETTERS = 'ABCDEFGHIJ';

/**
 * A contact sheet's picture sizes, on a site's sheet and on a taste sheet, which shows more of
 * them; its row labels' width, its column heads' height, and the white border round each picture.
 */
const sheetSizes = {
  site: { width: 1280, height: 720 },
  taste: { width: 800, height: 450 },
  label: 230,
  head: 110,
  border: 6
} as const;

export type Reads = (typeof reads)[number];

/**
 * A round's `shots.json`, which the judging scenario writes.
 */
export interface Shots {
  readonly sites: readonly string[];
  readonly views: readonly string[];
  readonly looks: readonly string[];
  readonly seeds: readonly number[];
  readonly lays: readonly Lay[];
}

/**
 * A look laid on a site on a seed: its stone count, and the largest share of a view's pixels it
 * changes against the baseline's same view, 0 for the baseline.
 */
export interface Lay {
  readonly look: string;
  readonly seed: number;
  readonly site: string;
  readonly stones: number;
  readonly changed: number;
}

/**
 * What one site of an agent's folder is: the proving site, and the look each letter stands for.
 */
export interface KeySite {
  readonly place: string;
  readonly letters: Readonly<Record<string, string>>;
}

/**
 * Per agent folder, such as `engineer-1`, its sites by their name there, such as `site1`.
 */
export type Key = Readonly<Record<string, Readonly<Record<string, KeySite>>>>;

/**
 * A picture of an agent's folder: its name there, and the shot it copies, under the round's
 * `shots/`.
 */
export interface Picture {
  readonly agent: string;
  readonly file: string;
  readonly shot: string;
}

export interface Verdict {
  readonly score: number;
  readonly reads: Reads;
}

/**
 * A judge's verdict on a look at a place.
 */
export interface Entry extends Verdict {
  readonly judge: Judge;
  readonly place: string;
  readonly look: string;
}

/**
 * A view a judge sees of each look of a site, on a seed.
 */
export interface JudgedView {
  readonly view: string;
  readonly seed: number;
}

/**
 * A look on a contact sheet: its name in the round, and the label the user reads over it.
 */
export interface SheetLook {
  readonly look: string;
  readonly label: string;
}

/**
 * A round's contact sheet: the round's folder and shots, the font of its text, and its looks.
 */
export interface Sheet {
  readonly folder: string;
  readonly shots: Shots;
  readonly font: string;
  readonly looks: readonly SheetLook[];
}

/**
 * A look on a site as a judge agent sees it: the agent, the site's name to it and the proving site
 * it stands for, the look, and the letter that hides the look.
 */
interface DealtLook {
  readonly agent: string;
  readonly site: string;
  readonly place: string;
  readonly look: string;
  readonly letter: string;
}

/**
 * A shot of a round: a look laid on a site on a seed, seen from a view.
 */
interface Take {
  readonly look: string;
  readonly seed: number;
  readonly site: string;
  readonly view: string;
}

/**
 * How a sheet's grid is drawn: its pictures' size and how many stand under each column's head, the
 * annotations of each head, its rows of pictures, and its title.
 */
interface Grid {
  readonly size: { readonly width: number; readonly height: number };
  readonly span: number;
  readonly heads: ReadonlyArray<readonly string[]>;
  readonly rows: ReadonlyArray<{ readonly label: string; readonly pictures: readonly string[] }>;
  readonly title: string;
}

if (import.meta.main) {
  try {
    await main(process.argv.slice(2));
  } catch (error) {
    console.error(error instanceof Error ? error.message : error);

    process.exitCode = 1;
  }
}

async function main([command, round, ...labels]: readonly string[]): Promise<void> {
  if (!round || (command != 'compose' && command != 'score' && command != 'sheets')) {
    throw new Error(
      'Usage: judging.ts compose|score <round>, or judging.ts sheets <round> <look>=<label>...'
    );
  }

  const folder = path.join(
    requireEnvironment('CSII_USERDATAPATH'),
    'ModsData',
    'BreakwaterTool',
    'Judging',
    round
  );

  const shots = JSON.parse(await readFile(path.join(folder, 'shots.json'), 'utf8')) as Shots;

  const looks = judgedLooks(shots);

  if (command == 'compose') {
    for (const dropped of shots.looks.filter(look => !looks.includes(look))) {
      const most = Math.max(
        ...shots.lays.filter(lay => lay.look == dropped).map(lay => lay.changed)
      );

      console.log(`${dropped} changes ${(100 * most).toFixed(2)} % of a view at most: not judged.`);
    }

    const { key, pictures } = compose(round, { ...shots, looks });

    await rm(path.join(folder, 'judges'), { recursive: true, force: true });

    for (const picture of pictures) {
      const target = path.join(folder, 'judges', picture.agent, picture.file);

      await mkdir(path.dirname(target), { recursive: true });
      await copyFile(path.join(folder, 'shots', picture.shot), target);
    }

    await writeFile(path.join(folder, 'key.json'), `${JSON.stringify(key, null, 2)}\n`);

    const letters = listed(looks.map((_, order) => letterOf(order)));

    for (const [agent, sites] of Object.entries(key)) {
      console.log(
        `${path.join(folder, 'judges', agent)}: ${Object.keys(sites).length} sites, ${letters}`
      );
    }

    return;
  }

  if (command == 'sheets') {
    await drawSheets(folder, shots, labels);

    return;
  }

  const table = tabulate(round, looks, await readEntries(folder));

  await writeFile(path.join(folder, 'scores.md'), table);

  console.log(table);
}

/**
 * The judges' verdicts of a round, from the key and each agent's report.
 */
async function readEntries(folder: string): Promise<Entry[]> {
  const key = JSON.parse(await readFile(path.join(folder, 'key.json'), 'utf8')) as Key;
  const entries: Entry[] = [];

  for (const agent of Object.keys(key)) {
    const report = await readFile(path.join(folder, 'reports', `${agent}.md`), 'utf8');

    entries.push(...readVerdicts(agent, key, lastJsonBlock(report)));
  }

  return entries;
}

/**
 * Draws contact sheets into the round's `sheets/`: one per site, for the user to choose between
 * looks, with each judge's verdict once the round is scored; or, after `--across <name>`, one taste
 * sheet of every site, for the user to choose between the ends of a control.
 */
async function drawSheets(folder: string, shots: Shots, labels: readonly string[]): Promise<void> {
  const [flag, name, ...ends] = labels;
  const isTaste = flag == '--across';

  if (isTaste && !name) {
    throw new Error('--across names the taste sheet.');
  }

  const isScored = await Bun.file(path.join(folder, 'scores.md')).exists();
  const entries = !isTaste && isScored ? await readEntries(folder) : [];
  const font = path.join(
    requireEnvironment('CSII_INSTALLATIONPATH'),
    'Cities2_Data',
    'Content',
    'Game',
    'UI',
    'Fonts',
    'Overpass-Bold.ttf'
  );

  const sheet: Sheet = { folder, shots, font, looks: sheetLooks(shots, isTaste ? ends : labels) };
  const files =
    isTaste && name
      ? [{ file: name, grid: tasteSheet(sheet, name) }]
      : shots.sites.map(site => ({ file: site, grid: siteSheet(sheet, site, entries) }));

  await mkdir(path.join(folder, 'sheets'), { recursive: true });

  for (const { file, grid } of files) {
    const output = path.join(folder, 'sheets', `${file}.jpg`);
    const child = Bun.spawn(['magick', ...gridArguments(font, grid), output], {
      stdout: 'ignore',
      stderr: 'pipe'
    });

    const [stderr, exitCode] = await Promise.all([new Response(child.stderr).text(), child.exited]);

    if (exitCode != 0) {
      throw new Error(`magick failed on ${file}: ${stderr.trim()}`);
    }

    console.log(output);
  }
}

/**
 * The looks a round deals to the judges: its baseline, then each look that changes a view of one
 * lay by `LEAST_CHANGE` at least.
 */
export function judgedLooks(shots: Shots): string[] {
  const [baseline, ...looks] = shots.looks;

  return baseline == null
    ? []
    : [
        baseline,
        ...looks.filter(look =>
          shots.lays.some(lay => lay.look == look && lay.changed >= LEAST_CHANGE)
        )
      ];
}

/**
 * The views a judge sees of each look of a site: the whole site on the first seed, then the near
 * views on each seed.
 */
export function judgedViews(shots: Shots): JudgedView[] {
  const [whole, ...near] = shots.views;
  const [firstSeed] = shots.seeds;

  if (whole == null || firstSeed == null) {
    throw new Error('The round has no view or no seed.');
  }

  return [
    { view: whole, seed: firstSeed },
    ...shots.seeds.flatMap(seed => near.map(view => ({ view, seed })))
  ];
}

/**
 * Deals a round's pictures into one folder per judge agent: each judge's sites in an order of its
 * own, a few per agent, and each site's looks under letters shuffled anew, each look in its judged
 * views.
 */
export function compose(round: string, shots: Shots): { key: Key; pictures: Picture[] } {
  const views = judgedViews(shots);
  const key: Record<string, Record<string, KeySite>> = {};
  const pictures: Picture[] = [];

  for (const judge of judges) {
    const places = shuffle(shots.sites, `${round}:${judge}`);
    let dealt = 0;

    for (const [group, size] of deal(places.length, SITES_PER_AGENT).entries()) {
      const agent = `${judge}-${group + 1}`;
      const sites: Record<string, KeySite> = {};

      for (const [index, place] of places.slice(dealt, dealt + size).entries()) {
        const site = `site${index + 1}`;
        const looks = shuffle(shots.looks, `${round}:${judge}:${place}`);

        sites[site] = {
          place,
          letters: Object.fromEntries(looks.map((look, order) => [letterOf(order), look]))
        };
        pictures.push(
          ...looks.flatMap((look, order) =>
            sitePictures({ agent, site, place, look, letter: letterOf(order) }, views)
          )
        );
      }

      key[agent] = sites;
      dealt += size;
    }
  }

  return { key, pictures };
}

/**
 * The sizes of the fewest groups of at most `most` that hold `count`, as even as they can be.
 */
export function deal(count: number, most: number): number[] {
  const groups = Math.ceil(count / most);

  return Array.from(
    { length: groups },
    (_, group) => Math.floor(count / groups) + (group < count % groups ? 1 : 0)
  );
}

/**
 * The items in an order of their own for each seed, the same for the same seed: sorted by the hash
 * of the seed and the item.
 */
export function shuffle(items: readonly string[], seed: string): string[] {
  const rank = (item: string): string =>
    createHash('sha256').update(`${seed}:${item}`).digest('hex');

  return items.toSorted((a, b) => rank(a).localeCompare(rank(b)));
}

/**
 * The last fenced JSON block of a judge's report, which holds its verdicts.
 */
export function lastJsonBlock(report: string): unknown {
  const blocks = [...report.matchAll(/```json\s*\n(?<json>[\s\S]*?)```/gu)];
  const last = blocks.at(-1)?.groups?.json;

  if (last == null) {
    throw new Error('The report ends on no ```json block.');
  }

  return JSON.parse(last);
}

/**
 * An agent's verdicts, by place and look, from its JSON block: a score and how it reads, for each
 * letter of each site it was given.
 */
export function readVerdicts(agent: string, key: Key, block: unknown): Entry[] {
  const judge = judges.find(name => agent.startsWith(`${name}-`));
  const sites = key[agent];

  if (!judge || !sites) {
    throw new Error(`No agent ${agent} in the key.`);
  }

  return Object.entries(sites).flatMap(([site, { place, letters }]) =>
    Object.entries(letters).map(([letter, look]) => {
      const verdict = field(field(block, site), letter);
      const score = field(verdict, 'score');
      const reading = field(verdict, 'reads');

      if (typeof score != 'number' || score < 0 || score > MOST_SCORE || !isReads(reading)) {
        throw new Error(`${agent} gives no score from 0 to 10 and reading for ${site} ${letter}.`);
      }

      return { judge, place, look, score, reads: reading };
    })
  );
}

/**
 * The round's scores as Markdown: per judge, each look's score at each place and how it reads, the
 * baseline's included, and its mean, then what the guards found on each candidate.
 * A candidate fails the reads guard where a judge reads it patched or cluttered on a place where
 * that judge reads the baseline clean, so a fault the baseline shares fails no candidate; in a
 * round with no baseline, wherever a judge reads it so.
 */
export function tabulate(
  round: string,
  looks: readonly string[],
  entries: readonly Entry[]
): string {
  const [first] = looks;
  const baseline = first == BASELINE ? first : undefined;
  const candidates = baseline == null ? looks : looks.slice(1);
  const places = [...new Set(entries.map(entry => entry.place))].sort();
  const lines = [
    `# Scores of ${round}`,
    '',
    baseline == null ? 'No baseline: every look is a candidate.' : `Baseline: \`${baseline}\`.`
  ];

  for (const judge of judges) {
    lines.push(
      '',
      `## ${judge}`,
      '',
      `| Site | ${looks.join(' | ')} |`,
      `|---${'|---'.repeat(looks.length)}|`
    );

    for (const place of places) {
      const cells = looks.map(look => {
        const entry = entryOf(entries, judge, place, look);

        return entry ? verdictText(entry) : '';
      });

      lines.push(`| ${place} | ${cells.join(' | ')} |`);
    }

    const means = looks.map(look =>
      mean(places.map(place => entryOf(entries, judge, place, look)?.score))
    );

    lines.push(`| Mean | ${means.map(value => value.toFixed(2)).join(' | ')} |`);
  }

  lines.push('', '## Guards', '');

  for (const look of candidates) {
    const faults = judges.flatMap(judge =>
      places.flatMap(place => {
        const entry = entryOf(entries, judge, place, look);
        const base = baseline == null ? undefined : entryOf(entries, judge, place, baseline);
        const found: string[] = [];

        if (entry && base && entry.score < base.score - MOST_DROP) {
          found.push(`${judge} at ${place}, ${entry.score} under ${base.score}`);
        }

        if (entry && entry.reads != 'clean' && (base?.reads ?? 'clean') == 'clean') {
          found.push(`${judge} reads ${place} ${entry.reads}`);
        }

        return found;
      })
    );

    lines.push(`- \`${look}\`: ${faults.length == 0 ? 'holds both' : faults.join('; ')}.`);
  }

  return `${lines.join('\n')}\n`;
}

/**
 * The looks a contact sheet shows, in the order given, from `<look>=<label>` arguments.
 */
export function sheetLooks(shots: Shots, labels: readonly string[]): SheetLook[] {
  if (labels.length == 0) {
    throw new Error('A sheet shows one look at least, given as <look>=<label>.');
  }

  return labels.map(argument => {
    const equals = argument.indexOf('=');
    const look = argument.slice(0, equals);
    const label = argument.slice(equals + 1);

    if (equals == -1 || !shots.looks.includes(look) || !label) {
      throw new Error(`${argument} is no <look>=<label> of a look of the round.`);
    }

    return { look, label };
  });
}

/**
 * A site's sheet: a column per look, under its label and caption, and a row per judged view, the
 * pictures the judges see.
 */
export function siteSheet(sheet: Sheet, site: string, entries: readonly Entry[]): Grid {
  return {
    size: sheetSizes.site,
    span: 1,
    heads: sheet.looks.map(({ look, label }) => [
      ...words('-pointsize 44 -fill #111 -annotate +0+8'),
      label,
      ...words('-pointsize 28 -fill #555 -annotate +0+66'),
      caption(sheet.shots, site, look, entries)
    ]),
    rows: judgedViews(sheet.shots).map(({ view, seed }) => ({
      label: `${view}\nseed ${seed}`,
      pictures: sheet.looks.flatMap(({ look }) =>
        shotArguments(sheet, sheetSizes.site, { look, seed, site, view })
      )
    })),
    title: `${site}  (${path.basename(sheet.folder)})`
  };
}

/**
 * A taste sheet: a column per look, under its label, holding its whole view, with its stone count,
 * and its close view on the round's first seed, and a row per site.
 */
export function tasteSheet(sheet: Sheet, name: string): Grid {
  const [whole, close] = sheet.shots.views;
  const [seed] = sheet.shots.seeds;

  if (whole == null || close == null || seed == null) {
    throw new Error('The round has no whole and close view, or no seed.');
  }

  return {
    size: sheetSizes.taste,
    span: 2,
    heads: sheet.looks.map(({ label }) => [
      ...words('-pointsize 48 -fill #111 -annotate +0+24'),
      label
    ]),
    rows: sheet.shots.sites.map(site => ({
      label: site,
      pictures: sheet.looks.flatMap(({ look }) => [
        ...shotArguments(
          sheet,
          sheetSizes.taste,
          { look, seed, site, view: whole },
          `${stonesOf(sheet.shots, site, look)} stones`
        ),
        ...shotArguments(sheet, sheetSizes.taste, { look, seed, site, view: close })
      ])
    })),
    title: `${name}  (whole, then close, seed ${seed})`
  };
}

/**
 * The line under a look's label on a site's sheet: its stone count on the first seed, then each
 * judge's verdict where the round is scored.
 */
export function caption(
  shots: Shots,
  site: string,
  look: string,
  entries: readonly Entry[]
): string {
  const verdicts = judges.flatMap(judge => {
    const entry = entryOf(entries, judge, site, look);

    return entry ? [`${judge} ${verdictText(entry)}`] : [];
  });

  return [`${stonesOf(shots, site, look)} stones`, ...verdicts].join('   ·   ');
}

/**
 * ImageMagick's arguments for a sheet's grid, the output file left to add.
 */
export function gridArguments(font: string, grid: Grid): string[] {
  const { label, head, border } = sheetSizes;
  const { width, height } = grid.size;
  const column = grid.span * (width + 2 * border);

  return [
    ...words(`-background white -font`),
    font,
    ...words(`( -size ${label}x${head} xc:white`),
    ...grid.heads.flatMap(annotations => [
      ...words(`( -size ${column}x${head} xc:white -gravity north`),
      ...annotations,
      ')'
    ]),
    ...words('+append )'),
    ...grid.rows.flatMap(row => [
      ...words(`( ( -size ${label}x${height + 2 * border} xc:white -gravity center`),
      ...words('-pointsize 30 -fill #111 -annotate +0+0'),
      row.label,
      ')',
      ...row.pictures,
      ...words('+append )')
    ]),
    ...words('-append -gravity north -splice 0x80 -gravity northwest'),
    ...words('-pointsize 52 -fill #111 -annotate +30+14'),
    grid.title,
    ...words('-quality 88')
  ];
}

/**
 * A shot of a sheet as ImageMagick's arguments: resized, with a note over its top left corner if
 * given, and a white border.
 */
function shotArguments(
  sheet: Sheet,
  { width, height }: Grid['size'],
  take: Take,
  note?: string
): string[] {
  const noted =
    note == undefined
      ? []
      : [
          ...words('-gravity northwest -pointsize 26 -fill #111'),
          ...words('-undercolor #ffffffcc -annotate +10+8'),
          ` ${note} `,
          '+undercolor'
        ];

  return [
    '(',
    path.join(sheet.folder, 'shots', shotOf(take)),
    ...words(`-resize ${width}x${height}`),
    ...noted,
    ...words(`-bordercolor white -border ${sheetSizes.border} )`)
  ];
}

/**
 * Command line arguments written as one string, split at its spaces.
 */
function words(text: string): string[] {
  return text.split(' ');
}

/**
 * A look's stone count on a site on the round's first seed.
 */
function stonesOf(shots: Shots, site: string, look: string): string {
  const [seed] = shots.seeds;
  const lay = shots.lays.find(
    candidate => candidate.look == look && candidate.site == site && candidate.seed == seed
  );

  return lay ? `${lay.stones}` : '?';
}

/**
 * Where a shot is under the round's `shots/`.
 */
function shotOf(take: Take): string {
  return path.join(take.look, `${take.seed}`, `${take.site}-${take.view}.jpg`);
}

/**
 * A verdict as the scores table and the sheets write it: the score, then how it reads unless clean.
 */
function verdictText(verdict: Verdict): string {
  return `${verdict.score}${verdict.reads == 'clean' ? '' : ` ${verdict.reads}`}`;
}

function mean(values: ReadonlyArray<number | undefined>): number {
  const present = values.filter(value => value != undefined);

  return present.reduce((sum, value) => sum + value, 0) / present.length;
}

/**
 * Items as a sentence lists them: `A, B and C`.
 */
function listed(items: readonly string[]): string {
  return items.length < 2 ? items.join('') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`;
}

function entryOf(
  entries: readonly Entry[],
  judge: Judge,
  place: string,
  look: string
): Entry | undefined {
  return entries.find(entry => entry.judge == judge && entry.place == place && entry.look == look);
}

function letterOf(order: number): string {
  const letter = LETTERS.charAt(order);

  if (!letter) {
    throw new Error(`A round shows ${LETTERS.length} looks at most.`);
  }

  return letter;
}

function sitePictures(dealt: DealtLook, views: readonly JudgedView[]): Picture[] {
  return views.map(({ view, seed }, index) => ({
    agent: dealt.agent,
    file: `${dealt.site}-${dealt.letter}-${index + 1}-${view}.jpg`,
    shot: shotOf({ look: dealt.look, seed, site: dealt.place, view })
  }));
}

function field(value: unknown, name: string): unknown {
  return typeof value == 'object' && value != null && Object.hasOwn(value, name)
    ? (value as Record<string, unknown>)[name]
    : undefined;
}

function isReads(value: unknown): value is Reads {
  return reads.some(reading => reading == value);
}

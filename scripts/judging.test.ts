import { describe, expect, test } from 'bun:test';
import {
  caption,
  compose,
  deal,
  type Entry,
  judgedLooks,
  judges,
  type KeySite,
  LEAST_CHANGE,
  lastJsonBlock,
  readVerdicts,
  type Sheet,
  type Shots,
  SITES_PER_AGENT,
  sheetLooks,
  shuffle,
  siteSheet,
  tabulate,
  tasteSheet
} from './judging';

const shots: Shots = {
  sites: ['jetty', 'lympia', 'level', 'inlet', 'noise', 'user-hook', 'bend'],
  views: ['whole', 'close'],
  looks: ['today', 'dense'],
  seeds: [1, 2],
  lays: [
    { look: 'today', seed: 1, site: 'jetty', stones: 700, changed: 0 },
    { look: 'dense', seed: 1, site: 'jetty', stones: 900, changed: 1 }
  ]
};

describe('deal', () => {
  test(`splits seven sites into the fewest agents of three sites at most, as even as can be`, () => {
    expect(deal(shots.sites.length, SITES_PER_AGENT)).toEqual([SITES_PER_AGENT, 2, 2]);
  });

  test(`gives one agent all the sites when they fit`, () => {
    expect(deal(SITES_PER_AGENT, SITES_PER_AGENT)).toEqual([SITES_PER_AGENT]);
  });
});

describe('shuffle', () => {
  test(`orders the same for the same seed, and otherwise for another`, () => {
    expect(shuffle(shots.sites, 'r1')).toEqual(shuffle(shots.sites, 'r1'));
    expect(shuffle(shots.sites, 'r1')).not.toEqual(shuffle(shots.sites, 'r2'));
    expect(shuffle(shots.sites, 'r1').toSorted()).toEqual(shots.sites.toSorted());
  });
});

describe('judgedLooks', () => {
  const round = (changes: readonly number[]): Shots => ({
    ...shots,
    looks: ['today', 'dense', 'loose'],
    lays: changes.map((changed, i) => ({
      look: i < 2 ? 'dense' : 'loose',
      seed: 1 + (i % 2),
      site: 'jetty',
      stones: 700,
      changed
    }))
  });

  test(`keeps the baseline, and each look that changes a view of one lay at least`, () => {
    expect(judgedLooks(round([0, LEAST_CHANGE, 1, 0]))).toEqual(['today', 'dense', 'loose']);
  });

  test(`drops a look that changes every view of every lay under the least change`, () => {
    expect(judgedLooks(round([LEAST_CHANGE / 2, 0, 1, 0]))).toEqual(['today', 'loose']);
  });
});

describe('compose', () => {
  const { key, pictures } = compose('r1', shots);

  const agentsOf = (judge: string): Array<Record<string, KeySite>> =>
    Object.entries(key)
      .filter(([agent]) => agent.startsWith(`${judge}-`))
      .map(([, sites]) => sites);

  const picturesOf = (agent: string, prefix: string): typeof pictures =>
    pictures.filter(picture => picture.agent == agent && picture.file.startsWith(prefix));

  test.each(judges)(`gives the %s every site once, three at most per agent`, judge => {
    const agents = agentsOf(judge);
    const places = agents.flatMap(sites => Object.values(sites).map(site => site.place));

    expect(places.toSorted()).toEqual(shots.sites.toSorted());
    expect(agents.every(sites => Object.keys(sites).length <= SITES_PER_AGENT)).toBe(true);
  });

  test(`shows per look the whole site on the first seed, then the near views on each seed`, () => {
    const site = key['engineer-1']?.site1;
    const look = site?.letters.A;
    const place = site?.place;

    const files = picturesOf('engineer-1', 'site1-A-').map(picture => [picture.file, picture.shot]);

    expect(files).toEqual([
      ['site1-A-1-whole.jpg', `${look}/1/${place}-whole.jpg`],
      ['site1-A-2-close.jpg', `${look}/1/${place}-close.jpg`],
      ['site1-A-3-close.jpg', `${look}/2/${place}-close.jpg`]
    ]);
  });

  test(`deals anew for another round, and the same for the same round`, () => {
    expect(compose('r1', shots).key).toEqual(key);
    expect(compose('r2', shots).key).not.toEqual(key);
  });
});

describe('readVerdicts', () => {
  const key = {
    'player-1': {
      site1: {
        place: 'jetty',
        letters: Object.fromEntries([
          ['A', 'dense'],
          ['B', 'today']
        ])
      }
    }
  };

  test(`reads the last block, its letters mapped back to the looks`, () => {
    const block = lastJsonBlock(
      'Verdict.\n```json\n{"site1": {"A": {"score": 4}}}\n```\nThen:\n```json\n' +
        '{"site1": {"A": {"score": 7, "reads": "patched"}, "B": {"score": 6.5, "reads": "clean"}}}\n' +
        '```\n'
    );

    expect(readVerdicts('player-1', key, block)).toEqual([
      { judge: 'player', place: 'jetty', look: 'dense', score: 7, reads: 'patched' },
      { judge: 'player', place: 'jetty', look: 'today', score: 6.5, reads: 'clean' }
    ]);
  });

  test(`refuses a block missing a letter`, () => {
    expect(() =>
      readVerdicts('player-1', key, {
        site1: Object.fromEntries([['A', { score: 7, reads: 'clean' }]])
      })
    ).toThrow('site1 B');
  });
});

describe('tabulate', () => {
  const entries: Entry[] = [
    { judge: 'engineer', place: 'jetty', look: 'baseline', score: 6, reads: 'clean' },
    { judge: 'engineer', place: 'jetty', look: 'dense', score: 5, reads: 'clean' },
    { judge: 'engineer', place: 'bend', look: 'baseline', score: 7, reads: 'clean' },
    { judge: 'engineer', place: 'bend', look: 'dense', score: 8, reads: 'cluttered' },
    { judge: 'player', place: 'jetty', look: 'baseline', score: 6, reads: 'patched' },
    { judge: 'player', place: 'jetty', look: 'dense', score: 6, reads: 'cluttered' },
    { judge: 'player', place: 'bend', look: 'baseline', score: 6, reads: 'clean' },
    { judge: 'player', place: 'bend', look: 'dense', score: 7, reads: 'clean' }
  ];

  const table = tabulate('r1', ['baseline', 'dense'], entries);

  test(`gives each look's score and reading per site, the baseline's too, and mean per judge`, () => {
    expect(table).toContain('| bend | 7 | 8 cluttered |');
    expect(table).toContain('| jetty | 6 patched | 6 cluttered |');
    expect(table).toContain('| Mean | 6.50 | 6.50 |');
  });

  test(`flags a drop past half a point, and a reading other than clean where the baseline reads clean`, () => {
    expect(table).toContain(
      '- `dense`: engineer reads bend cluttered; engineer at jetty, 5 under 6.'
    );
  });

  test(`without a baseline, flags every reading other than clean, on every look, and no drop`, () => {
    const candidates: Entry[] = [
      { judge: 'engineer', place: 'bend', look: 'loose', score: 7, reads: 'patched' },
      { judge: 'engineer', place: 'bend', look: 'dense', score: 5, reads: 'cluttered' },
      { judge: 'player', place: 'bend', look: 'loose', score: 7, reads: 'clean' },
      { judge: 'player', place: 'bend', look: 'dense', score: 7, reads: 'clean' }
    ];

    expect(tabulate('r2', ['loose', 'dense'], candidates)).toContain(
      ['- `loose`: engineer reads bend patched.', '- `dense`: engineer reads bend cluttered.'].join(
        '\n'
      )
    );
  });
});

describe('sheetLooks', () => {
  test(`reads each look and its label, in the order given, the label past the first =`, () => {
    expect(sheetLooks(shots, ['dense=Dense, n=2', 'today=Today'])).toEqual([
      { look: 'dense', label: 'Dense, n=2' },
      { look: 'today', label: 'Today' }
    ]);
  });

  test(`refuses a look the round does not hold, or one without a label`, () => {
    expect(() => sheetLooks(shots, ['loose=Loose'])).toThrow('loose=Loose');
    expect(() => sheetLooks(shots, ['today'])).toThrow('today');
  });
});

describe('siteSheet', () => {
  const sheet: Sheet = {
    folder: '/r1',
    shots,
    font: '/Overpass-Bold.ttf',
    looks: sheetLooks(shots, ['dense=Dense', 'today=Today'])
  };

  test(`shows the judges' pictures of the site, a row per judged view, the looks in turn`, () => {
    const rows = siteSheet(sheet, 'jetty', []).rows.map(row =>
      row.pictures.filter(argument => argument.endsWith('.jpg'))
    );

    expect(rows).toEqual([
      ['/r1/shots/dense/1/jetty-whole.jpg', '/r1/shots/today/1/jetty-whole.jpg'],
      ['/r1/shots/dense/1/jetty-close.jpg', '/r1/shots/today/1/jetty-close.jpg'],
      ['/r1/shots/dense/2/jetty-close.jpg', '/r1/shots/today/2/jetty-close.jpg']
    ]);
  });
});

describe('tasteSheet', () => {
  const sheet: Sheet = {
    folder: '/t1',
    shots,
    font: '/Overpass-Bold.ttf',
    looks: sheetLooks(shots, ['dense=Dense', 'today=Today'])
  };

  test(`shows a row per site, each look's whole then close view on the first seed`, () => {
    const grid = tasteSheet(sheet, 'density');
    const rows = grid.rows.map(row => row.pictures.filter(argument => argument.endsWith('.jpg')));

    expect(grid.rows.map(row => row.label)).toEqual([...shots.sites]);
    expect(rows[0]).toEqual([
      '/t1/shots/dense/1/jetty-whole.jpg',
      '/t1/shots/dense/1/jetty-close.jpg',
      '/t1/shots/today/1/jetty-whole.jpg',
      '/t1/shots/today/1/jetty-close.jpg'
    ]);
    expect(grid.rows[0]?.pictures).toContain(' 900 stones ');
  });
});

describe('caption', () => {
  test(`gives the look's stones on the first seed, then each judge's verdict`, () => {
    const entries: Entry[] = [
      { judge: 'player', place: 'jetty', look: 'dense', score: 7, reads: 'clean' },
      { judge: 'engineer', place: 'jetty', look: 'dense', score: 5.5, reads: 'cluttered' },
      { judge: 'engineer', place: 'bend', look: 'dense', score: 9, reads: 'clean' }
    ];

    expect(caption(shots, 'jetty', 'dense', entries)).toBe(
      '900 stones   ·   engineer 5.5 cluttered   ·   player 7'
    );
  });

  test(`gives the stones alone before the round is scored`, () => {
    expect(caption(shots, 'jetty', 'today', [])).toBe('700 stones');
  });
});

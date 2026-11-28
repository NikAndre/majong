#!/usr/bin/env node
// PreToolUse-хук: ограничивает, куда пишут и что читают агенты проекта.
// Правила взяты из agents_tile_match.xlsx (колонка «Доступ»).
// Основная сессия и агенты, которых нет в RULES, не ограничиваются.
// Bash этим хуком не проверяется — агенты с Bash соблюдают свои папки по инструкции.
import path from 'node:path';

const RULES = {
  'producer': {
    write: ['docs/'],
  },
  'gameplay-engineer': {
    write: ['game/', 'docs/specs/'],
    writeDeny: [
      'game/Assets/Levels/',
      'game/Assets/LevelTools/',
      'game/Assets/Packs/',
      'game/Assets/Scripts/Integrations/',
    ],
  },
  'level-designer': {
    write: ['game/Assets/Levels/', 'game/Assets/LevelTools/', 'reports/levels/', 'docs/specs/'],
  },
  'art-director': {
    write: ['game/Assets/Packs/', 'docs/specs/pack-manifest.md'],
    read: ['game/Assets/Packs/', 'docs/', 'reports/', 'store/', 'CLAUDE.md', '.claude/skills/'],
    denyExt: ['.cs', '.asmdef', '.asmref'],
  },
  'qa-reviewer': {
    write: ['reports/qa/'],
  },
  'release-liveops': {
    write: [
      'game/Assets/Scripts/Integrations/',
      'game/Assets/Plugins/',
      'game/Packages/',
      'game/ProjectSettings/',
      'store/',
      'docs/liveops/',
    ],
  },
};

const WRITE_TOOLS = new Set(['Write', 'Edit', 'MultiEdit', 'NotebookEdit']);
const READ_TOOLS = new Set(['Read', 'Glob', 'Grep']);

let raw = '';
for await (const chunk of process.stdin) raw += chunk;

let input;
try {
  input = JSON.parse(raw);
} catch {
  process.exit(0); // не наш формат — не мешаем
}

const agent = input.agent_type;
const rule = agent && RULES[agent];
if (!rule) process.exit(0);

const tool = input.tool_name;
const ti = input.tool_input || {};
const root = process.env.CLAUDE_PROJECT_DIR || input.cwd || process.cwd();

// Путь относительно корня проекта, через «/». null — путь вне проекта.
function relPath(p) {
  if (!p) return '';
  let s = String(p);
  const m = s.match(/^\/([a-zA-Z])\/(.*)$/); // /e/projects/... из Git Bash
  if (m) s = `${m[1]}:/${m[2]}`;
  const abs = path.resolve(root, s);
  const rel = path.relative(root, abs);
  if (rel.startsWith('..') || path.isAbsolute(rel)) return null;
  return rel.split(path.sep).join('/');
}

function under(rel, prefixes) {
  const r = rel.toLowerCase();
  return prefixes.some((p) => {
    const q = p.toLowerCase();
    if (q.endsWith('/')) return r === q.slice(0, -1) || r.startsWith(q);
    return r === q;
  });
}

function deny(msg) {
  process.stderr.write(`[path-guard] ${agent}: ${msg}\n`);
  process.exit(2);
}

if (WRITE_TOOLS.has(tool)) {
  const target = ti.file_path || ti.notebook_path;
  const rel = relPath(target);
  if (rel === null || rel === '') deny(`запись вне проекта запрещена (${target}).`);
  if (rule.writeDeny && under(rel, rule.writeDeny)) {
    deny(`"${rel}" — зона другого агента. Опиши, что нужно изменить, и верни это в основную сессию.`);
  }
  if (!under(rel, rule.write)) {
    deny(`запись в "${rel}" запрещена. Разрешено: ${rule.write.join(', ')}.`);
  }
  process.exit(0);
}

if (READ_TOOLS.has(tool) && (rule.read || rule.denyExt)) {
  const target = tool === 'Read' ? ti.file_path : ti.path;
  const rel = relPath(target);
  if (rel === null) deny(`чтение вне проекта запрещено (${target}).`);
  if (rule.denyExt) {
    const exts = rule.denyExt.map((e) => e.replace(/^\./, '')).join('|');
    const re = new RegExp(`\\.(${exts})(?![a-z0-9])`, 'i'); // .cs, но не .css
    const probe = [rel, ti.glob || '', tool === 'Glob' ? ti.pattern || '' : ''].join(' ');
    if (re.test(probe)) deny(`доступ к коду (${rule.denyExt.join(', ')}) запрещён.`);
  }
  if (rule.read && !under(rel, rule.read)) {
    deny(
      `чтение "${rel || '(корень проекта)'}" запрещено. Разрешено: ${rule.read.join(', ')}. ` +
        'Для Glob/Grep укажи path внутри разрешённых папок.'
    );
  }
  process.exit(0);
}

process.exit(0);

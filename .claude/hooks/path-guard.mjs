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
    // Bash — только curl к локальному ComfyUI; файлы (-o, @данные) — только внутри папки пака
    bash: { curlHosts: ['127.0.0.1:8188', 'localhost:8188'], filesUnder: ['game/Assets/Packs/'] },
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

// Разбор команды curl для агентов с правилом bash. null — команда разрешена, иначе текст причины.
function checkCurl(cmd, rule, relPathFn, underFn) {
  const c = String(cmd || '').trim();
  if ((c.match(/"/g) || []).length % 2 || (c.match(/'/g) || []).length % 2) return 'незакрытые кавычки.';
  const dq = [...c.matchAll(/"([^"]*)"/g)].map((x) => x[1]).join(' ');
  if (/[`$\\]/.test(dq)) return 'внутри двойных кавычек запрещены ` $ и \\.';
  const outside = c.replace(/"[^"]*"|'[^']*'/g, ' ');
  if (/[;&|`<>\n\r$\\]/.test(outside)) return 'вне кавычек запрещены ; & | ` < > $ \\ и перенос строки — только одиночный вызов curl.';
  const tokens = [];
  const re = /"([^"]*)"|'([^']*)'|(\S+)/g;
  let m;
  while ((m = re.exec(c))) tokens.push(m[1] ?? m[2] ?? m[3]);
  if (tokens[0] !== 'curl' && tokens[0] !== 'curl.exe') return 'разрешён только curl.';
  let urls = 0;
  for (let i = 1; i < tokens.length; i++) {
    const t = tokens[i];
    if (/^(-K|--config|-T|--upload-file|--proxy|-x|--unix-socket|--abstract-unix-socket|--connect-to|--resolve)$/.test(t)) {
      return `ключ ${t} запрещён.`;
    }
    let file = null;
    if (/^(-o|--output|--output-dir|-D|--dump-header|--trace|--trace-ascii|--stderr|-c|--cookie-jar)$/.test(t)) file = tokens[++i];
    else if (/^-o./.test(t)) file = t.slice(2);
    else if (/^(-d|--data|--data-binary|--data-raw|--data-urlencode|--json|-F|--form)$/.test(t)) {
      const v = tokens[++i] || '';
      const at = v.indexOf('@');
      if (at >= 0 && !/^--data-raw$/.test(t)) file = v.slice(at + 1).replace(/;.*$/, '');
    }
    if (file !== null) {
      const rel = relPathFn(file);
      if (rel === null || !underFn(rel, rule.filesUnder)) return `файл "${file}" вне разрешённых папок (${rule.filesUnder.join(', ')}).`;
      continue;
    }
    if (/^[a-z][a-z0-9+.-]*:\/\//i.test(t) || /^(localhost|127\.0\.0\.1)/i.test(t)) {
      urls++;
      const hm = t.match(/^(?:https?:\/\/)?([^/?#]+)/i);
      const host = hm ? hm[1].toLowerCase() : '';
      if (!/^https?:\/\//i.test(t) && !/^(localhost|127\.0\.0\.1)/i.test(t)) return `протокол не разрешён: ${t}`;
      if (!rule.curlHosts.includes(host)) return `адрес ${host} не разрешён. Разрешено: ${rule.curlHosts.join(', ')}.`;
    }
  }
  if (urls === 0) return 'в команде нет адреса ComfyUI.';
  return null;
}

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

if (tool === 'Bash' && rule.bash) {
  const why = checkCurl(ti.command, rule.bash, relPath, under);
  if (why) deny(`Bash: ${why}`);
  process.exit(0);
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

import * as AntdIcons from '@ant-design/icons';
import { createElement, useEffect, type ComponentType, type ReactNode } from 'react';

export type IconfontItem = {
  value: string;
  symbolId: string;
  name: string;
  label: string;
  source: 'iconfont' | 'svg';
};

type IconfontMeta = {
  css_prefix_text?: string;
  glyphs?: Array<{ name?: string; font_class?: string }>;
};

type IconComponent = ComponentType<Record<string, unknown>>;

const antdIconMap: Record<string, IconComponent> = {};
const outlined: string[] = [];
const filled: string[] = [];
const twoTone: string[] = [];

for (const [name, value] of Object.entries(AntdIcons)) {
  if (!/(Outlined|Filled|TwoTone)$/.test(name)) continue;
  if (typeof value !== 'function' && (typeof value !== 'object' || value === null)) continue;
  antdIconMap[name] = value as IconComponent;
  if (name.endsWith('Outlined')) outlined.push(name);
  else if (name.endsWith('Filled')) filled.push(name);
  else if (name.endsWith('TwoTone')) twoTone.push(name);
}

outlined.sort();
filled.sort();
twoTone.sort();

export const antdIconGroups = { outlined, filled, twoTone };

const jsModules = import.meta.glob('../assets/iconfont/*.js', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;
const jsonModules = import.meta.glob('../assets/iconfont/*.json', { import: 'default', eager: true }) as Record<string, IconfontMeta>;
const svgModules = import.meta.glob('../assets/iconfont/*.svg', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

const labelMap = new Map<string, string>();
for (const meta of Object.values(jsonModules)) {
  const prefix = meta?.css_prefix_text ?? 'icon-';
  for (const glyph of meta?.glyphs ?? []) {
    if (!glyph.font_class) continue;
    const id = `${prefix}${glyph.font_class}`;
    if (glyph.name) labelMap.set(id, glyph.name);
  }
}

const spriteSymbols = new Map<string, string>();
const iconfontList: IconfontItem[] = [];

for (const raw of Object.values(jsModules)) {
  if (typeof raw !== 'string') continue;
  const unescaped = raw.replace(/\\(["'/])/g, '$1');
  const matches = unescaped.matchAll(/<symbol\b[\s\S]*?<\/symbol>/gi);
  for (const match of matches) {
    const symbolMarkup = match[0];
    const idMatch = symbolMarkup.match(/\bid=["']([^"']+)["']/i);
    const id = idMatch?.[1]?.trim();
    if (!id) continue;
    if (!spriteSymbols.has(id)) {
      iconfontList.push({
        value: `iconfont:${id}`,
        symbolId: id,
        name: id,
        label: labelMap.get(id) || id,
        source: 'iconfont',
      });
    }
    spriteSymbols.set(id, symbolMarkup);
  }
}

for (const [filePath, raw] of Object.entries(svgModules)) {
  if (typeof raw !== 'string') continue;
  const fileName = filePath.split('/').pop() ?? '';
  const baseName = fileName.replace(/\.svg$/i, '');
  if (!baseName) continue;
  const svgMatch = raw.match(/<svg\b([^>]*)>([\s\S]*?)<\/svg>/i);
  if (!svgMatch) continue;
  const attrs = svgMatch[1] ?? '';
  const inner = svgMatch[2] ?? '';
  const viewBoxMatch = attrs.match(/\bviewBox=["']([^"']+)["']/i);
  let viewBox = viewBoxMatch?.[1];
  if (!viewBox) {
    const wMatch = attrs.match(/\bwidth=["'](\d+(?:\.\d+)?)["']/i);
    const hMatch = attrs.match(/\bheight=["'](\d+(?:\.\d+)?)["']/i);
    viewBox = wMatch && hMatch ? `0 0 ${wMatch[1]} ${hMatch[1]}` : '0 0 1024 1024';
  }
  const symbolId = `dreamless-svg-${baseName}`;
  const symbolMarkup = `<symbol id="${symbolId}" viewBox="${viewBox}">${inner}</symbol>`;
  if (!spriteSymbols.has(symbolId)) {
    iconfontList.push({
      value: `svg:${baseName}`,
      symbolId,
      name: baseName,
      label: baseName,
      source: 'svg',
    });
  }
  spriteSymbols.set(symbolId, symbolMarkup);
}

export const iconfontIcons: IconfontItem[] = iconfontList;

let spriteRegistered = false;

export function ensureIconfontSprite() {
  if (typeof document === 'undefined' || spriteSymbols.size === 0) return;
  const inject = () => {
    let container = document.getElementById('dreamless-iconfont-sprite') as SVGSVGElement | null;
    if (!container) {
      container = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
      container.id = 'dreamless-iconfont-sprite';
      container.setAttribute('aria-hidden', 'true');
      container.style.position = 'absolute';
      container.style.width = '0';
      container.style.height = '0';
      container.style.overflow = 'hidden';
      container.style.pointerEvents = 'none';
      document.body.prepend(container);
    }
    container.innerHTML = Array.from(spriteSymbols.values()).join('');
    spriteRegistered = true;
  };
  if (document.body) {
    inject();
  } else if (!spriteRegistered) {
    spriteRegistered = true;
    document.addEventListener('DOMContentLoaded', inject, { once: true });
  }
}

ensureIconfontSprite();

function IconfontGlyph({ symbolId }: { symbolId: string }) {
  useEffect(() => {
    ensureIconfontSprite();
  }, [symbolId]);
  return (
    <span role="img" className="anticon dreamless-iconfont" aria-label={symbolId}>
      <svg className="dreamless-iconfont-svg" aria-hidden="true" focusable="false">
        <use href={`#${symbolId}`} xlinkHref={`#${symbolId}`} />
      </svg>
    </span>
  );
}

export function renderIcon(name?: string): ReactNode | null {
  const key = name?.trim();
  if (!key) return null;
  if (key.startsWith('iconfont:')) {
    const symbolId = key.slice('iconfont:'.length);
    return symbolId ? <IconfontGlyph symbolId={symbolId} /> : null;
  }
  if (key.startsWith('svg:')) {
    const baseName = key.slice('svg:'.length);
    return baseName ? <IconfontGlyph symbolId={`dreamless-svg-${baseName}`} /> : null;
  }
  const AntdIcon = antdIconMap[key];
  if (AntdIcon) return createElement(AntdIcon);
  if (spriteSymbols.has(key)) return <IconfontGlyph symbolId={key} />;
  return null;
}

export function iconOf(name?: string): ReactNode {
  return renderIcon(name) ?? createElement(AntdIcons.TableOutlined);
}

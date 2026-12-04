import { DeleteOutlined, PlusOutlined } from '@ant-design/icons';
import { theme } from 'antd';
import type { CSSProperties, HTMLAttributes, ReactNode } from 'react';

export type FlowNodeStatus = 'wait' | 'process' | 'finish' | 'error';

export function FlowCanvas({ children }: { children: ReactNode }) {
  const { token } = theme.useToken();
  return (
    <div
      style={{
        minHeight: 420,
        maxHeight: '56vh',
        overflow: 'auto',
        padding: 24,
        borderRadius: token.borderRadiusLG,
        backgroundColor: token.colorFillQuaternary,
        backgroundImage: `radial-gradient(${token.colorFill} 1px, transparent 1px)`,
        backgroundSize: '18px 18px',
      }}
    >
      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', minWidth: 240 }}>{children}</div>
    </div>
  );
}

export function FlowTerminal({ label, tone }: { label: string; tone: 'start' | 'end' }) {
  const { token } = theme.useToken();
  const start = tone === 'start';
  return (
    <div
      style={{
        padding: '4px 18px',
        borderRadius: 999,
        background: start ? token.colorSuccessBg : token.colorFillSecondary,
        color: start ? token.colorSuccess : token.colorTextSecondary,
        border: `1px solid ${start ? token.colorSuccessBorder : token.colorBorder}`,
        lineHeight: '22px',
      }}
    >
      {label}
    </div>
  );
}

export function FlowEdge({ setNodeRef, hot, onInsert, insertLabel }: { setNodeRef?: (element: HTMLDivElement | null) => void; hot?: boolean; onInsert?: () => void; insertLabel?: string }) {
  const { token } = theme.useToken();
  const color = hot ? token.colorPrimary : token.colorBorder;
  return (
    <div ref={setNodeRef} style={{ position: 'relative', width: 240, height: onInsert ? 56 : 36, display: 'grid', placeItems: 'center' }}>
      <svg width="16" height={onInsert ? 56 : 36} aria-hidden>
        <line x1="8" y1="0" x2="8" y2={onInsert ? 46 : 26} stroke={color} strokeWidth="2" />
        <polygon points={onInsert ? '3,46 13,46 8,54' : '3,26 13,26 8,34'} fill={color} />
      </svg>
      {onInsert && (
        <button
          type="button"
          aria-label={insertLabel}
          onClick={onInsert}
          style={{
            position: 'absolute',
            width: 22,
            height: 22,
            display: 'grid',
            placeItems: 'center',
            padding: 0,
            borderRadius: '50%',
            border: `1px solid ${token.colorBorder}`,
            background: token.colorBgContainer,
            color: token.colorPrimary,
            cursor: 'pointer',
          }}
        >
          <PlusOutlined style={{ fontSize: 12 }} />
        </button>
      )}
    </div>
  );
}

export function FlowCard({
  title,
  meta,
  active,
  status = 'wait',
  dragging,
  onSelect,
  onDelete,
  deleteLabel,
  children,
  setNodeRef,
  handleProps,
}: {
  title: string;
  meta?: string;
  active?: boolean;
  status?: FlowNodeStatus;
  dragging?: boolean;
  onSelect?: () => void;
  onDelete?: () => void;
  deleteLabel?: string;
  children?: ReactNode;
  setNodeRef?: (element: HTMLDivElement | null) => void;
  handleProps?: HTMLAttributes<HTMLDivElement>;
}) {
  const { token } = theme.useToken();
  const palette: Record<FlowNodeStatus, { border: string; bar: string }> = {
    wait: { border: token.colorBorder, bar: token.colorFill },
    process: { border: token.colorPrimary, bar: token.colorPrimary },
    finish: { border: token.colorSuccess, bar: token.colorSuccess },
    error: { border: token.colorError, bar: token.colorError },
  };
  const color = palette[status];
  return (
    <div
      ref={setNodeRef}
      role={onSelect ? 'button' : undefined}
      tabIndex={onSelect ? 0 : undefined}
      onClick={onSelect}
      onKeyDown={onSelect ? (event) => { if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); onSelect(); } } : undefined}
      {...handleProps}
      style={{
        width: 240,
        textAlign: 'left',
        padding: '10px 12px',
        borderRadius: token.borderRadiusLG,
        border: `1px solid ${active ? token.colorPrimary : color.border}`,
        boxShadow: active ? `0 0 0 2px ${token.colorPrimaryBg}` : token.boxShadowTertiary,
        background: token.colorBgContainer,
        cursor: handleProps ? 'grab' : 'default',
        opacity: dragging ? 0.45 : 1,
        position: 'relative',
      }}
    >
      <div style={{ display: 'flex', gap: 8, alignItems: 'flex-start' }}>
        <span style={{ width: 4, alignSelf: 'stretch', borderRadius: 4, background: color.bar }} />
        <div style={{ flex: 1, minWidth: 0 }}>
          <div style={{ fontWeight: 600 }}>{title}</div>
          {meta ? <div style={{ marginTop: 4, color: token.colorTextSecondary, fontSize: 12 }}>{meta}</div> : null}
          {children}
        </div>
        {onDelete && (
          <button
            type="button"
            aria-label={deleteLabel}
            onPointerDown={(event) => event.stopPropagation()}
            onClick={(event) => { event.stopPropagation(); onDelete(); }}
            style={iconButton(token.colorError, token.borderRadius)}
          >
            <DeleteOutlined />
          </button>
        )}
      </div>
    </div>
  );
}

function iconButton(color: string, radius: number): CSSProperties {
  return {
    width: 24,
    height: 24,
    display: 'grid',
    placeItems: 'center',
    padding: 0,
    border: 0,
    borderRadius: radius,
    background: 'transparent',
    color,
    cursor: 'pointer',
  };
}

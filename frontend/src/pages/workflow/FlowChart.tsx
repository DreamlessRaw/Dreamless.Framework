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
      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', minWidth: 280 }}>{children}</div>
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
    <div
      ref={setNodeRef}
      style={{
        position: 'relative',
        width: 280,
        height: onInsert ? 56 : 36,
        display: 'grid',
        placeItems: 'center',
        borderRadius: token.borderRadius,
        border: hot ? `1px dashed ${token.colorPrimary}` : '1px dashed transparent',
        background: hot ? token.colorPrimaryBg : 'transparent',
        transition: 'background-color 0.15s, border-color 0.15s',
      }}
    >
      <svg width="16" height={onInsert ? 56 : 36} aria-hidden>
        <line x1="8" y1="0" x2="8" y2={onInsert ? 46 : 26} stroke={color} strokeWidth="2" />
        <polygon points={onInsert ? '3,46 13,46 8,54' : '3,26 13,26 8,34'} fill={color} />
      </svg>
      {onInsert && (
        <button
          type="button"
          title={insertLabel}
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
            border: `1px solid ${hot ? token.colorPrimary : token.colorBorder}`,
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
  badge,
  warning,
  active,
  status = 'wait',
  dragging,
  onSelect,
  onDelete,
  deleteLabel,
  actions,
  children,
  setNodeRef,
  handleProps,
}: {
  title: string;
  meta?: string;
  badge?: string;
  warning?: string;
  active?: boolean;
  status?: FlowNodeStatus;
  dragging?: boolean;
  onSelect?: () => void;
  onDelete?: () => void;
  deleteLabel?: string;
  actions?: ReactNode;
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
        width: 280,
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
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 6 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6, minWidth: 0, flex: 1 }}>
              {badge ? (
                <span style={{ fontSize: 11, fontWeight: 600, padding: '0 6px', borderRadius: 999, background: token.colorFillSecondary, color: token.colorTextSecondary, flexShrink: 0 }}>
                  {badge}
                </span>
              ) : null}
              <div style={{ fontWeight: 600, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{title}</div>
            </div>
            {(actions || onDelete) ? (
              <div
                style={{ display: 'inline-flex', alignItems: 'center', gap: 2, flexShrink: 0 }}
                onPointerDown={(event) => event.stopPropagation()}
                onClick={(event) => event.stopPropagation()}
              >
                {actions}
                {onDelete && (
                  <button
                    type="button"
                    aria-label={deleteLabel}
                    title={deleteLabel}
                    onClick={onDelete}
                    style={iconButton(token.colorError, token.borderRadius)}
                  >
                    <DeleteOutlined />
                  </button>
                )}
              </div>
            ) : null}
          </div>
          {meta ? <div style={{ marginTop: 4, color: token.colorTextSecondary, fontSize: 12 }}>{meta}</div> : null}
          {children}
          {warning ? <div style={{ marginTop: 4, color: token.colorError, fontSize: 12 }}>{warning}</div> : null}
        </div>
      </div>
    </div>
  );
}

export function FlowActionButton({
  icon,
  label,
  disabled,
  danger,
  onClick,
}: {
  icon: ReactNode;
  label: string;
  disabled?: boolean;
  danger?: boolean;
  onClick: () => void;
}) {
  const { token } = theme.useToken();
  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      disabled={disabled}
      onClick={onClick}
      style={{
        ...iconButton(danger ? token.colorError : token.colorTextSecondary, token.borderRadius),
        opacity: disabled ? 0.35 : 1,
        cursor: disabled ? 'not-allowed' : 'pointer',
      }}
    >
      {icon}
    </button>
  );
}

function iconButton(color: string, radius: number): CSSProperties {
  return {
    width: 22,
    height: 22,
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

import { ProFormDatePicker, ProFormDigit, ProFormSelect, ProFormText, ProFormTextArea } from '@ant-design/pro-components';
import { Fragment, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { usePageColumns, type ColumnMeta } from './columns';

type Props = {
  pageCode: string;
  skip?: string[];
  renderers?: Record<string, (column: ColumnMeta) => ReactNode>;
  leading?: ReactNode;
  trailing?: ReactNode;
  extras?: { after: string; node: ReactNode }[];
};

export function FormGrid({ children }: { children: ReactNode }) {
  return <div className="form-grid">{children}</div>;
}

export function FormCol({ wide, children }: { wide?: boolean; children: ReactNode }) {
  return <div className={wide ? 'form-grid-wide' : undefined}>{children}</div>;
}

export const wideModal = {
  width: 'min(1080px, calc(100vw - 48px))',
  bodyStyle: { maxHeight: '72vh', overflowX: 'hidden' as const, overflowY: 'auto' as const },
};

export default function SchemaFields({ pageCode, skip = ['createTime', 'deptName'], renderers = {}, leading, trailing, extras = [] }: Props) {
  const { t } = useTranslation();
  const { columns } = usePageColumns(pageCode);
  return (
    <FormGrid>
      {leading}
      {columns.filter((column) => column.canView && !skip.includes(column.field)).map((column) => (
        <Fragment key={column.field}>
          <FormCol>
            {renderField(column, renderers, t)}
          </FormCol>
          {extras.filter((extra) => extra.after === column.field).map((extra) => extra.node)}
        </Fragment>
      ))}
      {trailing}
    </FormGrid>
  );
}

function renderField(column: ColumnMeta, renderers: Record<string, (column: ColumnMeta) => ReactNode>, t: (key: string) => string) {
  if (renderers[column.field]) return renderers[column.field](column);
  const disabled = !column.canEdit;
  const rules = column.lockVisible ? [{ required: true, whitespace: true }] : undefined;
  if (column.valueType === 'select' || column.dictCode || column.options.length > 0) {
    const options = column.dictCode === 'bool'
      ? [{ label: t('common.yes'), value: true }, { label: t('common.no'), value: false }]
      : column.options.map((option) => ({
        label: option.label,
        value: /Id$/i.test(column.field) && /^-?\d+$/.test(option.value) ? Number(option.value) : option.value,
      }));
    return <ProFormSelect name={column.field} label={column.label} disabled={disabled} rules={rules} showSearch options={options as never} />;
  }
  if (column.valueType === 'digit') {
    return <ProFormDigit name={column.field} label={column.label} disabled={disabled} rules={rules} fieldProps={{ style: { width: '100%' } }} />;
  }
  if (column.valueType === 'date' || column.valueType === 'dateTime') {
    return <ProFormDatePicker name={column.field} label={column.label} disabled={disabled} rules={rules} fieldProps={{ format: 'YYYY-MM-DD', style: { width: '100%' } }} />;
  }
  if (column.valueType === 'textarea') {
    return <ProFormTextArea name={column.field} label={column.label} disabled={disabled} rules={rules} fieldProps={{ autoSize: { minRows: 2, maxRows: 4 } }} />;
  }
  return <ProFormText name={column.field} label={column.label} disabled={disabled} rules={rules} />;
}

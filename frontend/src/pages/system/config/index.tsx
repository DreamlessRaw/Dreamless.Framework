import { UploadOutlined } from '@ant-design/icons';
import { ModalForm, ProFormDigit, ProFormSelect, ProFormSwitch, ProFormText, ProFormTextArea } from '@ant-design/pro-components';
import { App, Button, Form, Space, Upload } from 'antd';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import SchemaFields, { wideModal } from '@/components/SchemaFields';
import type { ColumnMeta } from '@/components/columns';
import { useSiteConfig } from '@/theme/siteConfig';

export default function ConfigPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const { reloadSiteConfig } = useSiteConfig();
  const actionRef = useRef<AdminTableRef>(null);
  const [open, setOpen] = useState(false);
  const [current, setCurrent] = useState<Record<string, unknown>>();

  const toInitialValues = (row?: Record<string, unknown>) => {
    if (!row) return { valueType: 'text', sort: 100, status: 'Enabled' };
    const valueType = String(row.valueType || 'text');
    let configValue = row.configValue;
    if (valueType === 'bool') {
      configValue = configValue === true || configValue === 'true';
    } else if (valueType === 'number' && configValue != null && configValue !== '') {
      const parsed = Number(configValue);
      if (!Number.isNaN(parsed)) configValue = parsed;
    }
    return { ...row, configValue };
  };

  return (
    <>
      <AdminTable
        ref={actionRef}
        pageCode="system:config"
        headerTitle={t('config.title')}
        permissions={{
          create: 'system:config:add',
          edit: 'system:config:edit',
          delete: 'system:config:delete',
          import: 'system:config:import',
          export: 'system:config:export',
        }}
        importUrl="/configs/import"
        exportUrl="/configs/export"
        templateUrl="/configs/import-template"
        request={(params) => api.get('/configs', { params }).then((response) => response.data)}
        onCreate={() => { setCurrent(undefined); setOpen(true); }}
        onEdit={(row) => { setCurrent(row); setOpen(true); }}
        onDelete={async (row) => {
          await api.delete(`/configs/${row.id}`);
          await reloadSiteConfig();
        }}
        cellRenderers={{
          configValue: (value, row) => {
            const type = String(row.valueType || 'text');
            if (type === 'image') {
              return value ? <img src={String(value)} alt="" style={{ height: 28, maxWidth: 96, objectFit: 'contain', borderRadius: 4 }} /> : '-';
            }
            if (type === 'password') {
              return value ? '••••••••' : '-';
            }
            if (type === 'bool') {
              return value === true || value === 'true' ? t('common.yes') : t('common.no');
            }
            return value == null || value === '' ? '-' : String(value);
          },
        }}
      />
      <ModalForm
        title={current ? t('common.edit') : t('common.create')}
        open={open}
        width={wideModal.width}
        initialValues={toInitialValues(current)}
        modalProps={{ destroyOnHidden: true, onCancel: () => setOpen(false), styles: { body: wideModal.bodyStyle } }}
        onFinish={async (values) => {
          const rawValue = values.configValue;
          const configValue = rawValue == null ? null : typeof rawValue === 'boolean' ? (rawValue ? 'true' : 'false') : String(rawValue);
          const payload = { ...values, configValue };
          if (current?.id) await api.put(`/configs/${current.id}`, payload);
          else await api.post('/configs', payload);
          message.success(t('common.saved'));
          setOpen(false);
          actionRef.current?.reload();
          await reloadSiteConfig();
          return true;
        }}
      >
        <SchemaFields
          pageCode="system:config"
          skip={['createTime', 'isSystem']}
          renderers={{
            configKey: (column) => (
              <ProFormText
                name="configKey"
                label={column.label}
                disabled={!column.canEdit || !!current?.isSystem}
                rules={[{ required: true, whitespace: true }]}
              />
            ),
            valueType: (column) => (
              <ProFormSelect
                name="valueType"
                label={column.label}
                disabled={!column.canEdit || !!current?.isSystem}
                options={column.options as never}
              />
            ),
            configValue: (column) => <ConfigValueField column={column} />,
          }}
        />
      </ModalForm>
    </>
  );
}

function ConfigValueField({ column }: { column: ColumnMeta }) {
  const { t } = useTranslation();
  const form = Form.useFormInstance();
  const valueType = (Form.useWatch('valueType', form) as string | undefined) || 'text';
  const value = Form.useWatch('configValue', form) as string | undefined;
  const disabled = !column.canEdit;

  if (valueType === 'image') {
    return (
      <>
        <ProFormText name="configValue" hidden />
        <Form.Item label={column.label}>
          <Space align="center" wrap>
            {value ? (
              <img src={value} alt="" style={{ height: 40, maxWidth: 140, objectFit: 'contain', borderRadius: 6, border: '1px solid rgba(0, 0, 0, 0.1)', padding: 2 }} />
            ) : null}
            <Upload
              disabled={disabled}
              accept="image/*,.ico"
              showUploadList={false}
              customRequest={async ({ file, onSuccess, onError }) => {
                try {
                  const body = new FormData();
                  body.append('file', file as File);
                  const response = await api.post<{ url: string }>('/configs/logo', body);
                  form.setFieldValue('configValue', response.data.url);
                  onSuccess?.({});
                } catch (error) {
                  onError?.(error as Error);
                }
              }}
            >
              <Button disabled={disabled} icon={<UploadOutlined />}>{t('config.uploadLogo')}</Button>
            </Upload>
            {value && !disabled ? (
              <Button size="small" onClick={() => form.setFieldValue('configValue', '')}>{t('config.clearLogo')}</Button>
            ) : null}
          </Space>
        </Form.Item>
      </>
    );
  }

  if (valueType === 'password') {
    return <ProFormText.Password name="configValue" label={column.label} disabled={disabled} />;
  }

  if (valueType === 'bool') {
    return <ProFormSwitch name="configValue" label={column.label} disabled={disabled} />;
  }

  if (valueType === 'number') {
    return <ProFormDigit name="configValue" label={column.label} disabled={disabled} fieldProps={{ style: { width: '100%' } }} />;
  }

  if (valueType === 'textarea') {
    return <ProFormTextArea name="configValue" label={column.label} disabled={disabled} fieldProps={{ autoSize: { minRows: 2, maxRows: 5 } }} />;
  }

  return <ProFormText name="configValue" label={column.label} disabled={disabled} />;
}

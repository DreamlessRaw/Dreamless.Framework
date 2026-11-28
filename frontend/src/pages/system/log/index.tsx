import { App, Modal, Space, Switch } from 'antd';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable from '@/components/AdminTable';

export default function LogPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const [target, setTarget] = useState('');
  const [enabled, setEnabled] = useState(true);
  const [saving, setSaving] = useState(false);
  const [current, setCurrent] = useState<Record<string, unknown>>();
  useEffect(() => {
    void api.get<{ target: string; enabled: boolean }>('/logs/target').then((response) => {
      setTarget(response.data.target);
      setEnabled(response.data.enabled);
    });
  }, []);

  const change = async (checked: boolean) => {
    setSaving(true);
    try {
      const response = await api.put<{ enabled: boolean }>('/logs/enabled', { enabled: checked });
      setEnabled(response.data.enabled);
      message.success(response.data.enabled ? t('log.recordingOn') : t('log.recordingOff'));
    } finally {
      setSaving(false);
    }
  };

  return (
    <>
      <AdminTable
        pageCode="system:log"
        headerTitle={(
          <Space>
            <span>{enabled ? (target ? `${t('log.title')} · ${target}` : t('log.title')) : `${t('log.title')} · ${t('log.closed')}`}</span>
            <Switch checked={enabled} loading={saving} checkedChildren={t('log.recording')} unCheckedChildren={t('log.closed')} onChange={(checked) => { void change(checked); }} />
          </Space>
        )}
        request={(params) => api.get('/logs', { params }).then((response) => response.data)}
        actions={[{ key: 'detail', label: t('log.detail'), onClick: (row) => setCurrent(row) }]}
      />
      <Modal
        title={t('log.detail')}
        open={!!current}
        footer={null}
        width={860}
        onCancel={() => setCurrent(undefined)}
        destroyOnHidden
      >
        <section>
          <h4>{t('log.request')}</h4>
          <pre className="log-payload">{String(current?.request || '-')}</pre>
        </section>
        <section>
          <h4>{t('log.response')}</h4>
          <pre className="log-payload">{String(current?.response || '-')}</pre>
        </section>
      </Modal>
    </>
  );
}

import { ModalForm, ProFormTextArea } from '@ant-design/pro-components';
import { App, Tabs } from 'antd';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import { wideModal } from '@/components/SchemaFields';
import { ApprovalDetail } from '../ApprovalDetail';

export default function TaskPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const actionRef = useRef<AdminTableRef>(null);
  const [tab, setTab] = useState('pending');
  const [acting, setActing] = useState<{ id: number; approve: boolean }>();
  const [detailId, setDetailId] = useState<number>();

  return (
    <>
      <Tabs
        activeKey={tab}
        onChange={setTab}
        items={[{ key: 'pending', label: t('approval.pending') }, { key: 'done', label: t('approval.done') }]}
      />
      <AdminTable
        key={tab}
        ref={actionRef}
        pageCode="workflow:task"
        headerTitle={t('approval.tasks')}
        request={(params) => api.get('/approvals/tasks', { params: { ...params, status: tab === 'pending' ? 'Pending' : undefined, done: tab === 'done' ? true : undefined } }).then((response) => response.data)}
        actions={[
          { key: 'view', label: t('approval.view'), onClick: (row) => setDetailId(Number(row.requestId)) },
          {
            key: 'approve',
            label: t('approval.approve'),
            className: 'success-link',
            permission: 'workflow:task:approve',
            visible: () => tab === 'pending',
            onClick: (row) => setActing({ id: Number(row.id), approve: true }),
          },
          {
            key: 'reject',
            label: t('approval.reject'),
            permission: 'workflow:task:approve',
            className: 'danger-link',
            visible: () => tab === 'pending',
            onClick: (row) => setActing({ id: Number(row.id), approve: false }),
          },
        ]}
      />
      <ModalForm
        title={acting?.approve ? t('approval.approve') : t('approval.reject')}
        open={acting != null}
        width={wideModal.width}
        modalProps={{ destroyOnHidden: true, onCancel: () => setActing(undefined), styles: { body: wideModal.bodyStyle } }}
        onFinish={async (values) => {
          if (!acting) return false;
          await api.post(`/approvals/tasks/${acting.id}/${acting.approve ? 'approve' : 'reject'}`, values);
          message.success(acting.approve ? t('approval.approved') : t('approval.rejected'));
          setActing(undefined);
          actionRef.current?.reload();
          return true;
        }}
      >
        <ProFormTextArea name="comment" label={t('approval.comment')} fieldProps={{ autoSize: { minRows: 3, maxRows: 6 } }} />
      </ModalForm>
      <ApprovalDetail id={detailId} open={detailId != null} onClose={() => setDetailId(undefined)} />
    </>
  );
}

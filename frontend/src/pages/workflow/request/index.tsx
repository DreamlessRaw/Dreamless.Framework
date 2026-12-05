import { ModalForm, ProFormSelect } from '@ant-design/pro-components';
import { App } from 'antd';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import SchemaFields, { wideModal } from '@/components/SchemaFields';
import { ApprovalDetail } from '../ApprovalDetail';

export default function RequestPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const actionRef = useRef<AdminTableRef>(null);
  const [open, setOpen] = useState(false);
  const [detailId, setDetailId] = useState<number>();

  return (
    <>
      <AdminTable
        ref={actionRef}
        pageCode="workflow:request"
        headerTitle={t('approval.requests')}
        permissions={{ create: 'workflow:request:add' }}
        request={(params) => api.get('/approvals/requests', { params }).then((response) => response.data)}
        onCreate={() => setOpen(true)}
        actions={[
          { key: 'view', label: t('approval.view'), onClick: (row) => setDetailId(Number(row.id)) },
          {
            key: 'cancel',
            label: t('approval.cancel'),
            className: 'warning-link',
            permission: 'workflow:request:cancel',
            confirm: t('approval.confirmCancel'),
            visible: (row) => row.status === 'Running',
            onClick: async (row) => {
              await api.post(`/approvals/requests/${row.id}/cancel`);
              message.success(t('approval.cancelled'));
              actionRef.current?.reload();
            },
          },
        ]}
      />
      <ModalForm
        title={t('approval.start')}
        open={open}
        width={wideModal.width}
        modalProps={{ destroyOnHidden: true, onCancel: () => setOpen(false), styles: { body: wideModal.bodyStyle } }}
        onFinish={async (values) => {
          await api.post('/approvals/requests', values);
          message.success(t('approval.submitted'));
          setOpen(false);
          actionRef.current?.reload();
          return true;
        }}
      >
        <ProFormSelect
          name="flowId"
          label={t('approval.flow')}
          rules={[{ required: true }]}
          request={async () => {
            const response = await api.get<{ id: number; name: string }[]>('/approvals/flow-options');
            return response.data.map((item) => ({ label: item.name, value: item.id }));
          }}
        />
        <SchemaFields pageCode="workflow:request" skip={['bizType', 'bizId', 'flowName', 'applicantName', 'status', 'currentStep', 'createTime', 'finishedTime']} />
      </ModalForm>
      <ApprovalDetail id={detailId} open={detailId != null} onClose={() => setDetailId(undefined)} />
    </>
  );
}

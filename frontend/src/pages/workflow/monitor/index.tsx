import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable from '@/components/AdminTable';
import { ApprovalDetail } from '../ApprovalDetail';

export default function MonitorPage() {
  const { t } = useTranslation();
  const [detailId, setDetailId] = useState<number>();
  return (
    <>
      <AdminTable
        pageCode="workflow:monitor"
        headerTitle={t('approval.monitor')}
        permissions={{ }}
        request={(params) => api.get('/approvals/monitor', { params }).then((response) => response.data)}
        actions={[{ key: 'view', label: t('approval.view'), onClick: (row) => setDetailId(Number(row.id)) }]}
      />
      <ApprovalDetail id={detailId} open={detailId != null} onClose={() => setDetailId(undefined)} />
    </>
  );
}

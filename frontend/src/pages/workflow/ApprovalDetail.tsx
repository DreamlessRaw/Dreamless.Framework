import { Drawer, Tag, Timeline, Typography } from 'antd';
import dayjs from 'dayjs';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import { FlowCanvas, FlowCard, FlowEdge, FlowTerminal, type FlowNodeStatus } from '@/pages/workflow/FlowChart';

export type ApprovalDetailData = {
  id: number;
  title: string;
  content: string;
  flowName: string;
  bizType?: string;
  bizId?: number | null;
  applicantName: string;
  status: string;
  currentSort: number;
  createTime: string;
  finishedTime?: string;
  steps: {
    sort: number;
    name: string;
    signMode: string;
    approverText: string;
    tasks: { id: number; assigneeName: string; status: string; comment?: string; actedTime?: string }[];
  }[];
  records: { id: number; stepName?: string; actorName: string; action: string; comment?: string; createTime: string }[];
};

function stepStatus(detail: ApprovalDetailData, step: ApprovalDetailData['steps'][number]): FlowNodeStatus {
  if (step.tasks.some((task) => task.status === 'Rejected') || (detail.status === 'Rejected' && step.sort === detail.currentSort)) return 'error';
  if (detail.status === 'Approved' || step.sort < detail.currentSort) return 'finish';
  if (detail.status === 'Running' && step.sort === detail.currentSort) return 'process';
  if (detail.status !== 'Cancelled' && step.tasks.some((task) => task.status === 'Approved')) return 'finish';
  return 'wait';
}

const statusColor: Record<string, string> = {
  Running: 'processing',
  Approved: 'success',
  Rejected: 'error',
  Cancelled: 'default',
  Pending: 'processing',
  Skipped: 'default',
};

const timelineColor: Record<string, string> = {
  Submit: 'blue',
  Approved: 'green',
  Rejected: 'red',
  Cancelled: 'gray',
};

export function ApprovalDetail({ id, open, onClose }: { id?: number; open: boolean; onClose: () => void }) {
  const { t } = useTranslation();
  const [detail, setDetail] = useState<ApprovalDetailData>();
  useEffect(() => {
    if (!open || !id) return;
    void api.get<ApprovalDetailData>(`/approvals/requests/${id}`).then((response) => setDetail(response.data));
  }, [open, id]);

  const label = (group: string, value?: string) => (value ? t(`approval.${group}.${value}`) : '');
  return (
    <Drawer title={detail?.title || t('approval.view')} open={open} width={560} onClose={onClose} destroyOnHidden>
      {detail && (
        <>
          <Typography.Paragraph type="secondary">
            {detail.flowName} · {detail.applicantName}
            {detail.bizId != null ? ` · ${t('approval.bizId')} #${detail.bizId}` : ''}
          </Typography.Paragraph>
          <Tag color={statusColor[detail.status]}>{label('status', detail.status)}</Tag>
          <Typography.Paragraph style={{ marginTop: 16, whiteSpace: 'pre-wrap' }}>{detail.content}</Typography.Paragraph>
          <FlowCanvas>
            <FlowTerminal label={t('approval.begin')} tone="start" />
            {detail.steps.map((step) => (
              <div key={step.sort}>
                <FlowEdge />
                <FlowCard title={step.name} meta={`${label('sign', step.signMode)} · ${step.approverText}`} status={stepStatus(detail, step)}>
                  {step.tasks.map((task) => (
                    <div key={task.id} style={{ marginTop: 4, fontSize: 12, display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 6 }}>
                      <span>{task.assigneeName}</span>
                      <Tag color={statusColor[task.status]} style={{ marginInlineEnd: 0 }}>{label('task', task.status)}</Tag>
                      {task.comment ? <span>{task.comment}</span> : null}
                    </div>
                  ))}
                </FlowCard>
              </div>
            ))}
            <FlowEdge />
            <FlowTerminal label={t('approval.endNode')} tone="end" />
          </FlowCanvas>
          <Timeline
            style={{ marginTop: 24 }}
            items={detail.records.map((record) => ({
              color: timelineColor[record.action] ?? 'blue',
              children: (
                <div>
                  <div>{record.actorName} {label('action', record.action)} {record.stepName || ''}</div>
                  <Typography.Text type="secondary">{dayjs(record.createTime).format('YYYY-MM-DD HH:mm')}</Typography.Text>
                  {record.comment ? <div>{record.comment}</div> : null}
                </div>
              ),
            }))}
          />
        </>
      )}
    </Drawer>
  );
}

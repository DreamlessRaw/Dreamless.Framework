import { DndContext, DragOverlay, PointerSensor, pointerWithin, useDraggable, useDroppable, useSensor, useSensors, type DragEndEvent } from '@dnd-kit/core';
import { ModalForm } from '@ant-design/pro-components';
import { App, Empty, Form, Input, Select, Typography, theme } from 'antd';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import SchemaFields, { wideModal } from '@/components/SchemaFields';
import { FlowCanvas, FlowCard, FlowEdge, FlowTerminal } from '@/pages/workflow/FlowChart';

type Lookups = {
  users: { id: number; userName: string; nickName: string }[];
  roles: { id: number; name: string; code: string }[];
};

type StepValue = { name?: string; approverKind?: string; approverId?: number; signMode?: string };

const emptyStep = { name: '', approverKind: 'User', signMode: 'Any' };

export default function FlowPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const actionRef = useRef<AdminTableRef>(null);
  const [open, setOpen] = useState(false);
  const [current, setCurrent] = useState<Record<string, unknown>>();
  const [lookups, setLookups] = useState<Lookups>({ users: [], roles: [] });

  const show = async (row?: Record<string, unknown>) => {
    const response = await api.get<Lookups>('/approvals/lookups');
    setLookups(response.data);
    if (row?.id) {
      const detail = await api.get(`/approvals/flows/${row.id}`);
      setCurrent(detail.data);
    } else {
      setCurrent(undefined);
    }
    setOpen(true);
  };

  return (
    <>
      <AdminTable
        ref={actionRef}
        pageCode="workflow:flow"
        headerTitle={t('approval.flows')}
        permissions={{ create: 'workflow:flow:add', edit: 'workflow:flow:edit', delete: 'workflow:flow:delete' }}
        request={(params) => api.get('/approvals/flows', { params }).then((response) => response.data)}
        onCreate={() => { void show(); }}
        onEdit={(row) => { void show(row); }}
        onDelete={async (row) => { await api.delete(`/approvals/flows/${row.id}`); }}
      />
      <ModalForm
        title={current ? t('common.edit') : t('common.create')}
        open={open}
        width={wideModal.width}
        initialValues={current ?? { status: 'Enabled', steps: [emptyStep] }}
        modalProps={{ destroyOnHidden: true, onCancel: () => setOpen(false), styles: { body: wideModal.bodyStyle } }}
        onFinish={async (values) => {
          if (current?.id) await api.put(`/approvals/flows/${current.id}`, values);
          else await api.post('/approvals/flows', values);
          message.success(t('common.saved'));
          setOpen(false);
          actionRef.current?.reload();
          return true;
        }}
      >
        <SchemaFields pageCode="workflow:flow" skip={['createTime', 'stepCount']} />
        <FlowDesigner lookups={lookups} />
      </ModalForm>
    </>
  );
}

function FlowDesigner({ lookups }: { lookups: Lookups }) {
  const { t } = useTranslation();
  const { token } = theme.useToken();
  const form = Form.useFormInstance();
  const steps = (Form.useWatch('steps', form) ?? []) as StepValue[];
  const [selected, setSelected] = useState(0);
  const [draggingKey, setDraggingKey] = useState<string>();
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }));

  return (
    <Form.List name="steps">
      {(fields, { add, remove, move }) => {
        const indexOf = (key: string) => fields.findIndex((field) => String(field.key) === key);
        const place = (from: number, slot: number) => (slot > from ? slot - 1 : slot);
        const onDragEnd = (event: DragEndEvent) => {
          setDraggingKey(undefined);
          const { active, over } = event;
          if (!over || !String(over.id).startsWith('slot-')) return;
          const from = indexOf(String(active.id).replace('step-', ''));
          const slot = Number(String(over.id).replace('slot-', ''));
          if (from < 0 || Number.isNaN(slot)) return;
          const to = place(from, slot);
          if (to === from) return;
          move(from, to);
          setSelected(to);
        };
        const selectedField = fields[Math.min(selected, fields.length - 1)];
        const draggingField = fields.find((field) => String(field.key) === draggingKey);
        const draggingStep = draggingField ? steps[draggingField.name] : undefined;
        return (
          <div style={{ marginTop: 8 }}>
            <div style={{ marginBottom: 8 }}>
              <strong>{t('approval.diagram')}</strong>
              <Typography.Paragraph type="secondary" style={{ marginBottom: 0 }}>{t('approval.chartHint')}</Typography.Paragraph>
            </div>
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 16, alignItems: 'stretch' }}>
              <div style={{ flex: '1 1 320px', minWidth: 0 }}>
                <DndContext sensors={sensors} collisionDetection={pointerWithin} onDragStart={(event) => setDraggingKey(String(event.active.id).replace('step-', ''))} onDragCancel={() => setDraggingKey(undefined)} onDragEnd={onDragEnd}>
                  <FlowCanvas>
                    <FlowTerminal label={t('approval.begin')} tone="start" />
                    {fields.map((field, index) => (
                      <div key={field.key}>
                        <DropSlot id={`slot-${index}`} onInsert={() => { add(emptyStep, index); setSelected(index); }} />
                        <StepNode
                          id={field.key}
                          step={steps[field.name]}
                          lookups={lookups}
                          active={selectedField?.key === field.key}
                          dragging={draggingKey === String(field.key)}
                          onSelect={() => setSelected(index)}
                          onDelete={fields.length > 1 ? () => { remove(field.name); setSelected(Math.max(0, index - 1)); } : undefined}
                        />
                      </div>
                    ))}
                    <DropSlot id={`slot-${fields.length}`} onInsert={() => { add(emptyStep, fields.length); setSelected(fields.length); }} />
                    <FlowTerminal label={t('approval.endNode')} tone="end" />
                  </FlowCanvas>
                  <DragOverlay>
                    {draggingStep ? <FlowCard title={draggingStep.name || t('approval.unnamed')} meta={approverText(draggingStep, lookups, t)} /> : null}
                  </DragOverlay>
                </DndContext>
              </div>
              <div style={{ flex: '1 1 260px', padding: 12, border: `1px solid ${token.colorBorderSecondary}`, borderRadius: token.borderRadiusLG }}>
                <strong>{t('approval.nodeProps')}</strong>
                {selectedField ? (
                  <StepFields fieldName={selectedField.name} lookups={lookups} />
                ) : (
                  <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('approval.pickNode')} />
                )}
                {fields.filter((field) => field.key !== selectedField?.key).map((field) => (
                  <div key={field.key} hidden><StepFields fieldName={field.name} lookups={lookups} /></div>
                ))}
              </div>
            </div>
          </div>
        );
      }}
    </Form.List>
  );
}

function DropSlot({ id, onInsert }: { id: string; onInsert: () => void }) {
  const { t } = useTranslation();
  const { setNodeRef, isOver } = useDroppable({ id });
  return <FlowEdge setNodeRef={setNodeRef} hot={isOver} onInsert={onInsert} insertLabel={t('approval.insert')} />;
}

function StepNode({ id, step, lookups, active, dragging, onSelect, onDelete }: { id: number; step?: StepValue; lookups: Lookups; active: boolean; dragging: boolean; onSelect: () => void; onDelete?: () => void }) {
  const { t } = useTranslation();
  const { attributes, listeners, setNodeRef } = useDraggable({ id: `step-${id}` });
  return (
    <FlowCard
      title={step?.name || t('approval.unnamed')}
      meta={approverText(step, lookups, t)}
      active={active}
      dragging={dragging}
      onSelect={onSelect}
      onDelete={onDelete}
      deleteLabel={t('common.delete')}
      setNodeRef={setNodeRef}
      handleProps={{ ...attributes, ...listeners }}
    />
  );
}

function StepFields({ fieldName, lookups }: { fieldName: number; lookups: Lookups }) {
  const { t } = useTranslation();
  const form = Form.useFormInstance();
  const kind = Form.useWatch(['steps', fieldName, 'approverKind'], form);
  const options = kind === 'Role'
    ? lookups.roles.map((role) => ({ label: role.name, value: role.id }))
    : lookups.users.map((user) => ({ label: user.nickName || user.userName, value: user.id }));
  return (
    <>
      <Form.Item name={[fieldName, 'name']} label={t('approval.stepName')} rules={[{ required: true, whitespace: true }]} style={{ marginTop: 12 }}>
        <Input placeholder={t('approval.stepName')} />
      </Form.Item>
      <Form.Item name={[fieldName, 'approverKind']} label={t('approval.approverKind')}>
        <Select
          options={[{ label: t('approval.user'), value: 'User' }, { label: t('approval.role'), value: 'Role' }]}
          onChange={() => form.setFieldValue(['steps', fieldName, 'approverId'], undefined)}
        />
      </Form.Item>
      <Form.Item name={[fieldName, 'approverId']} label={t('approval.approver')} rules={[{ required: true }]}>
        <Select showSearch optionFilterProp="label" options={options} placeholder={t('approval.approver')} />
      </Form.Item>
      <Form.Item name={[fieldName, 'signMode']} label={t('approval.signMode')}>
        <Select options={[{ label: t('approval.any'), value: 'Any' }, { label: t('approval.all'), value: 'All' }]} />
      </Form.Item>
    </>
  );
}

function approverText(step: StepValue | undefined, lookups: Lookups, t: (key: string) => string) {
  if (!step) return '';
  const sign = step.signMode === 'All' ? t('approval.all') : t('approval.any');
  const name = step.approverKind === 'Role'
    ? lookups.roles.find((role) => role.id === step.approverId)?.name
    : lookups.users.find((user) => user.id === step.approverId)?.nickName
      || lookups.users.find((user) => user.id === step.approverId)?.userName;
  return name ? `${sign} · ${name}` : sign;
}

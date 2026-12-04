import { ArrowDownOutlined, ArrowUpOutlined, CopyOutlined, DeleteOutlined, PlusOutlined } from '@ant-design/icons';
import { DndContext, DragOverlay, PointerSensor, pointerWithin, useDraggable, useDroppable, useSensor, useSensors, type DragEndEvent } from '@dnd-kit/core';
import { ModalForm } from '@ant-design/pro-components';
import { App, Button, Empty, Form, Input, Segmented, Select, Space, Tag, Typography, theme } from 'antd';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import SchemaFields, { wideModal } from '@/components/SchemaFields';
import { FlowActionButton, FlowCanvas, FlowCard, FlowEdge, FlowTerminal } from '@/pages/workflow/FlowChart';

type Lookups = {
  users: { id: number; userName: string; nickName: string }[];
  roles: { id: number; name: string; code: string }[];
};

type StepValue = {
  name?: string;
  approverKind?: 'User' | 'Role';
  approverIds?: number[];
  approverId?: number;
  signMode?: 'Any' | 'All';
};

const emptyStep: StepValue = { name: '', approverKind: 'User', approverIds: [], signMode: 'Any' };

export default function FlowPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const actionRef = useRef<AdminTableRef>(null);
  const [open, setOpen] = useState(false);
  const [selected, setSelected] = useState(0);
  const [current, setCurrent] = useState<Record<string, unknown>>();
  const [lookups, setLookups] = useState<Lookups>({ users: [], roles: [] });

  const show = async (row?: Record<string, unknown>) => {
    const response = await api.get<Lookups>('/approvals/lookups');
    setLookups(response.data);
    setSelected(0);
    if (row?.id) {
      const detail = await api.get(`/approvals/flows/${row.id}`);
      const data = detail.data as Record<string, unknown> & { steps?: StepValue[] };
      const steps = (data.steps ?? []).map((step) => ({
        ...step,
        approverKind: step.approverKind === 'Role' ? 'Role' : 'User',
        signMode: step.signMode === 'All' ? 'All' : 'Any',
        approverIds: step.approverIds?.length ? step.approverIds : step.approverId ? [step.approverId] : [],
      }));
      setCurrent({ ...data, steps });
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
        actions={[
          {
            key: 'enable',
            label: t('approval.enable'),
            className: 'success-link',
            permission: 'workflow:flow:edit',
            visible: (row) => row.status !== 'Enabled',
            onClick: async (row) => {
              await api.put(`/approvals/flows/${row.id}/status`, { status: 'Enabled' });
              message.success(t('common.saved'));
              actionRef.current?.reload();
            },
          },
          {
            key: 'disable',
            label: t('approval.disable'),
            className: 'warning-link',
            permission: 'workflow:flow:edit',
            visible: (row) => row.status === 'Enabled',
            onClick: async (row) => {
              await api.put(`/approvals/flows/${row.id}/status`, { status: 'Disabled' });
              message.success(t('common.saved'));
              actionRef.current?.reload();
            },
          },
        ]}
      />
      <ModalForm
        title={current ? t('common.edit') : t('common.create')}
        open={open}
        width={wideModal.width}
        initialValues={current ?? { status: 'Enabled', bizType: 'General', steps: [{ ...emptyStep }] }}
        modalProps={{ destroyOnHidden: true, onCancel: () => setOpen(false), styles: { body: wideModal.bodyStyle } }}
        onFinishFailed={(errorInfo) => {
          const stepError = errorInfo.errorFields.find((item) => item.name[0] === 'steps' && typeof item.name[1] === 'number');
          if (stepError) {
            const index = Number(stepError.name[1]);
            setSelected(index);
            message.warning(t('approval.fixStep', { index: index + 1 }));
          }
        }}
        onFinish={async (values) => {
          const rawSteps = Array.isArray(values.steps) ? (values.steps as StepValue[]) : [];
          const normalizedSteps = rawSteps.map((step) => {
            const ids = (step.approverIds?.length ? step.approverIds : (step.approverId ? [step.approverId] : []))
              .map((id) => Number(id))
              .filter((id) => id > 0);
            const approverKind = step.approverKind === 'Role' ? 'Role' : 'User';
            const signMode = approverKind === 'User' && ids.length <= 1 ? 'Any' : (step.signMode === 'All' ? 'All' : 'Any');
            return {
              ...step,
              approverKind,
              approverId: ids[0] ?? 0,
              approverIds: ids,
              signMode,
            };
          });
          const payload = { ...values, steps: normalizedSteps };
          if (current?.id) await api.put(`/approvals/flows/${current.id}`, payload);
          else await api.post('/approvals/flows', payload);
          message.success(t('common.saved'));
          setOpen(false);
          actionRef.current?.reload();
          return true;
        }}
      >
        <SchemaFields pageCode="workflow:flow" skip={['createTime', 'stepCount']} />
        <FlowDesigner lookups={lookups} selected={selected} onSelect={setSelected} />
      </ModalForm>
    </>
  );
}

function FlowDesigner({ lookups, selected, onSelect }: { lookups: Lookups; selected: number; onSelect: (index: number) => void }) {
  const { t } = useTranslation();
  const { token } = theme.useToken();
  const form = Form.useFormInstance();
  const steps = (Form.useWatch('steps', form) ?? []) as StepValue[];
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
          onSelect(to);
        };
        const selectedIndex = fields.length > 0 ? Math.min(selected, fields.length - 1) : 0;
        const selectedField = fields[selectedIndex];
        const draggingField = fields.find((field) => String(field.key) === draggingKey);
        const draggingStep = draggingField ? steps[draggingField.name] : undefined;
        return (
          <div style={{ marginTop: 8 }}>
            <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', gap: 8, marginBottom: 8 }}>
              <div>
                <strong>{t('approval.diagram')}</strong>
                <Typography.Text type="secondary" style={{ marginLeft: 8, fontSize: 12 }}>
                  {t('approval.stepCount', { count: fields.length })}
                </Typography.Text>
                <Typography.Paragraph type="secondary" style={{ marginBottom: 0 }}>{t('approval.chartHint')}</Typography.Paragraph>
              </div>
              <Button
                type="primary"
                ghost
                size="small"
                icon={<PlusOutlined />}
                onClick={() => {
                  add({ ...emptyStep }, fields.length);
                  onSelect(fields.length);
                }}
              >
                {t('approval.addStep')}
              </Button>
            </div>
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 16, alignItems: 'stretch' }}>
              <div style={{ flex: '1 1 340px', minWidth: 0 }}>
                <DndContext sensors={sensors} collisionDetection={pointerWithin} onDragStart={(event) => setDraggingKey(String(event.active.id).replace('step-', ''))} onDragCancel={() => setDraggingKey(undefined)} onDragEnd={onDragEnd}>
                  <FlowCanvas>
                    <FlowTerminal label={t('approval.begin')} tone="start" />
                    {fields.map((field, index) => {
                      const step = steps[field.name];
                      const moveUp = () => {
                        if (index <= 0) return;
                        move(index, index - 1);
                        onSelect(index - 1);
                      };
                      const moveDown = () => {
                        if (index >= fields.length - 1) return;
                        move(index, index + 1);
                        onSelect(index + 1);
                      };
                      const duplicate = () => {
                        const clone: StepValue = {
                          ...step,
                          approverIds: [...(step?.approverIds ?? [])],
                        };
                        add(clone, index + 1);
                        onSelect(index + 1);
                      };
                      const removeStep = () => {
                        remove(field.name);
                        onSelect(Math.max(0, index - 1));
                      };
                      return (
                        <div key={field.key}>
                          <DropSlot id={`slot-${index}`} onInsert={() => { add({ ...emptyStep }, index); onSelect(index); }} />
                          <StepNode
                            id={field.key}
                            index={index}
                            step={step}
                            lookups={lookups}
                            active={selectedField?.key === field.key}
                            dragging={draggingKey === String(field.key)}
                            onSelect={() => onSelect(index)}
                            actions={(
                              <>
                                <FlowActionButton icon={<ArrowUpOutlined />} label={t('approval.moveUp')} disabled={index === 0} onClick={moveUp} />
                                <FlowActionButton icon={<ArrowDownOutlined />} label={t('approval.moveDown')} disabled={index === fields.length - 1} onClick={moveDown} />
                                <FlowActionButton icon={<CopyOutlined />} label={t('approval.duplicateStep')} onClick={duplicate} />
                                {fields.length > 1 ? (
                                  <FlowActionButton icon={<DeleteOutlined />} label={t('common.delete')} danger onClick={removeStep} />
                                ) : null}
                              </>
                            )}
                          />
                        </div>
                      );
                    })}
                    <DropSlot id={`slot-${fields.length}`} onInsert={() => { add({ ...emptyStep }, fields.length); onSelect(fields.length); }} />
                    <FlowTerminal label={t('approval.endNode')} tone="end" />
                  </FlowCanvas>
                  <DragOverlay>
                    {draggingStep ? <FlowCard title={draggingStep.name || t('approval.unnamed')} meta={approverSummary(draggingStep, lookups, t)} /> : null}
                  </DragOverlay>
                </DndContext>
              </div>
              <div style={{ flex: '1 1 280px', padding: 14, border: `1px solid ${token.colorBorderSecondary}`, borderRadius: token.borderRadiusLG }}>
                <strong>
                  {t('approval.nodeProps')}
                  {selectedField ? ` · ${t('approval.stepIndex', { index: selectedIndex + 1 })}` : ''}
                </strong>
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

function StepNode({
  id,
  index,
  step,
  lookups,
  active,
  dragging,
  onSelect,
  actions,
}: {
  id: number;
  index: number;
  step?: StepValue;
  lookups: Lookups;
  active: boolean;
  dragging: boolean;
  onSelect: () => void;
  actions?: React.ReactNode;
}) {
  const { t } = useTranslation();
  const { attributes, listeners, setNodeRef } = useDraggable({ id: `step-${id}` });
  const names = resolveApproverNames(step, lookups);
  const incomplete = !step?.name?.trim() || names.length === 0;
  const multiEffective = step?.approverKind === 'Role' || names.length > 1;
  const signLabel = step?.signMode === 'All' ? t('approval.all') : t('approval.any');

  return (
    <FlowCard
      title={step?.name?.trim() || t('approval.unnamed')}
      badge={`#${index + 1}`}
      status={incomplete ? 'error' : 'wait'}
      warning={incomplete ? t('approval.incompleteStep') : undefined}
      active={active}
      dragging={dragging}
      onSelect={onSelect}
      actions={actions}
      setNodeRef={setNodeRef}
      handleProps={{ ...attributes, ...listeners }}
    >
      {names.length > 0 ? (
        <Space size={[4, 4]} wrap style={{ marginTop: 6 }}>
          {multiEffective ? (
            <Tag color={step?.signMode === 'All' ? 'purple' : 'blue'} style={{ marginInlineEnd: 0 }}>
              {signLabel}
            </Tag>
          ) : null}
          {names.slice(0, 3).map((name, itemIndex) => (
            <Tag key={`${name}-${itemIndex}`} style={{ marginInlineEnd: 0 }}>
              {name}
            </Tag>
          ))}
          {names.length > 3 ? <Tag style={{ marginInlineEnd: 0 }}>+{names.length - 3}</Tag> : null}
        </Space>
      ) : null}
    </FlowCard>
  );
}

function StepFields({ fieldName, lookups }: { fieldName: number; lookups: Lookups }) {
  const { t } = useTranslation();
  const form = Form.useFormInstance();
  const kind = Form.useWatch(['steps', fieldName, 'approverKind'], form) as 'User' | 'Role' | undefined;
  const selectedIds = Form.useWatch(['steps', fieldName, 'approverIds'], form) as number[] | undefined;
  const signMode = Form.useWatch(['steps', fieldName, 'signMode'], form) as 'Any' | 'All' | undefined;

  const options = kind === 'Role'
    ? lookups.roles.map((role) => ({ label: `${role.name} (${role.code})`, value: role.id }))
    : lookups.users.map((user) => ({ label: user.nickName ? `${user.nickName} (${user.userName})` : user.userName, value: user.id }));

  const multiEffective = kind === 'Role' || (Array.isArray(selectedIds) && selectedIds.length > 1);
  const signHint = !multiEffective
    ? t('approval.signSingleHint')
    : signMode === 'All'
      ? t('approval.signAllHint')
      : t('approval.signAnyHint');

  return (
    <>
      <Form.Item name={[fieldName, 'name']} label={t('approval.stepName')} rules={[{ required: true, whitespace: true }]} style={{ marginTop: 12 }}>
        <Input maxLength={64} placeholder={t('approval.stepName')} />
      </Form.Item>
      <Form.Item name={[fieldName, 'approverKind']} label={t('approval.approverKind')}>
        <Segmented
          block
          options={[
            { label: t('approval.user'), value: 'User' },
            { label: t('approval.role'), value: 'Role' },
          ]}
          onChange={() => form.setFieldValue(['steps', fieldName, 'approverIds'], [])}
        />
      </Form.Item>
      <Form.Item
        name={[fieldName, 'approverIds']}
        label={t('approval.approver')}
        rules={[{ type: 'array', required: true, min: 1 }]}
      >
        <Select
          mode="multiple"
          showSearch
          allowClear
          maxTagCount="responsive"
          optionFilterProp="label"
          options={options}
          placeholder={t('approval.approverMultiHint')}
        />
      </Form.Item>
      <Form.Item label={t('approval.signMode')} style={{ marginBottom: 0 }}>
        <Form.Item name={[fieldName, 'signMode']} noStyle>
          <Segmented
            block
            disabled={!multiEffective}
            options={[
              { label: t('approval.any'), value: 'Any' },
              { label: t('approval.all'), value: 'All' },
            ]}
          />
        </Form.Item>
        <Typography.Text type="secondary" style={{ display: 'block', marginTop: 6, fontSize: 12 }}>
          {signHint}
        </Typography.Text>
      </Form.Item>
    </>
  );
}

function resolveApproverNames(step: StepValue | undefined, lookups: Lookups): string[] {
  if (!step) return [];
  const ids = step.approverIds?.length ? step.approverIds : step.approverId ? [step.approverId] : [];
  if (step.approverKind === 'Role') {
    return ids.map((id) => lookups.roles.find((role) => role.id === id)?.name).filter((name): name is string => !!name);
  }
  return ids
    .map((id) => {
      const user = lookups.users.find((item) => item.id === id);
      return user ? (user.nickName || user.userName) : undefined;
    })
    .filter((name): name is string => !!name);
}

function approverSummary(step: StepValue | undefined, lookups: Lookups, t: (key: string) => string) {
  if (!step) return '';
  const sign = step.signMode === 'All' ? t('approval.all') : t('approval.any');
  const names = resolveApproverNames(step, lookups);
  const text = names.join('、');
  if (step.approverKind === 'Role' || names.length > 1) {
    return text ? `${sign} · ${text}` : sign;
  }
  return text || sign;
}

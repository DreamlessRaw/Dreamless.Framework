import { ModalForm, ProFormSelect, ProFormText, ProFormTreeSelect } from '@ant-design/pro-components';
import { ApartmentOutlined, UserOutlined } from '@ant-design/icons';
import { App, Avatar, Button, Card, Empty, Form, Input, Tree, Upload } from 'antd';
import type { DataNode } from 'antd/es/tree';
import { useEffect, useMemo, useRef, useState, type Key } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import { useAuth } from '@/auth/AuthContext';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import SchemaFields, { FormCol, wideModal } from '@/components/SchemaFields';
import type { ColumnMeta } from '@/components/columns';

type Dept = { id: number; name: string; children?: Dept[] };

export default function UserPage() {
  const { t } = useTranslation();
  const { message, modal } = App.useApp();
  const { profile } = useAuth();
  const roleFloor = profile?.isHostAdmin ? 1 : (profile?.roleLevel ?? 999);
  const actionRef = useRef<AdminTableRef>(null);
  const [open, setOpen] = useState(false);
  const [passwordOpen, setPasswordOpen] = useState(false);
  const [current, setCurrent] = useState<Record<string, unknown>>();
  const [depts, setDepts] = useState<Dept[]>([]);
  const [deptKeyword, setDeptKeyword] = useState('');
  const [selectedDeptId, setSelectedDeptId] = useState<number>();
  const [expandedDeptKeys, setExpandedDeptKeys] = useState<Key[]>([]);
  const selectedDeptIdRef = useRef<number | undefined>(undefined);
  selectedDeptIdRef.current = selectedDeptId;
  const didMountRef = useRef(false);
  const [roles, setRoles] = useState<{ id: number; name: string; level: number }[]>([]);
  const [positions, setPositions] = useState<{ id: number; name: string }[]>([]);
  const [defaultPassword, setDefaultPassword] = useState('Admin@123456');

  useEffect(() => {
    void api.get<Dept[]>('/depts/tree').then((response) => {
      setDepts(response.data);
      setExpandedDeptKeys(collectParentKeys(response.data, (item) => item.id));
    });
    void api.get('/roles', { params: { page: 1, pageSize: 200 } }).then((response) => setRoles(response.data.items));
    void api.get('/positions', { params: { page: 1, pageSize: 200 } }).then((response) => setPositions(response.data.items));
    void api.get<{ password: string }>('/users/default-password').then((response) => {
      if (response.data.password) setDefaultPassword(response.data.password);
    }).catch(() => {});
  }, []);

  useEffect(() => {
    if (!didMountRef.current) {
      didMountRef.current = true;
      return;
    }
    actionRef.current?.reload(true);
  }, [selectedDeptId]);

  const deptTreeData = useMemo(() => buildDeptTreeNodes(depts, deptKeyword), [depts, deptKeyword]);
  const selectedDeptName = useMemo(() => findDeptName(depts, selectedDeptId), [depts, selectedDeptId]);
  const treeExpandedKeys = useMemo(
    () => (deptKeyword.trim() ? collectParentKeys(deptTreeData, (node) => node.key) : expandedDeptKeys),
    [deptKeyword, deptTreeData, expandedDeptKeys],
  );

  return (
    <>
      <div className="user-layout">
        <Card
          className="user-dept-card"
          size="small"
          title={<span><ApartmentOutlined style={{ marginRight: 6 }} />{t('dashboard.depts')}</span>}
          extra={selectedDeptId != null ? <a onClick={() => setSelectedDeptId(undefined)}>{t('user.allDepts')}</a> : null}
        >
          <Input.Search
            allowClear
            size="small"
            value={deptKeyword}
            placeholder={t('user.deptSearch')}
            onChange={(event) => setDeptKeyword(event.target.value)}
            style={{ marginBottom: 8 }}
          />
          <div
            className={`user-dept-all${selectedDeptId == null ? ' active' : ''}`}
            onClick={() => setSelectedDeptId(undefined)}
          >
            {t('user.allDepts')}
          </div>
          {deptTreeData.length > 0 ? (
            <Tree
              blockNode
              treeData={deptTreeData}
              expandedKeys={treeExpandedKeys}
              onExpand={(keys) => setExpandedDeptKeys(keys)}
              selectedKeys={selectedDeptId != null ? [selectedDeptId] : []}
              onSelect={(keys) => {
                const next = keys[0] != null ? Number(keys[0]) : undefined;
                setSelectedDeptId((prev) => (prev === next ? undefined : next));
              }}
            />
          ) : (
            <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('user.deptEmpty')} />
          )}
        </Card>
        <div className="user-table-pane">
          <AdminTable
            ref={actionRef}
            pageCode="system:user"
            headerTitle={selectedDeptName ? `${t('dashboard.users')} · ${selectedDeptName}` : t('dashboard.users')}
            permissions={{ create: 'system:user:add', edit: 'system:user:edit', delete: 'system:user:delete', import: 'system:user:import', export: 'system:user:export' }}
            importUrl="/users/import"
            exportUrl="/users/export"
            exportParams={selectedDeptId != null ? { deptId: selectedDeptId } : undefined}
            templateUrl="/users/import-template"
            request={(params) => api.get('/users', {
              params: selectedDeptIdRef.current != null ? { ...params, deptId: selectedDeptIdRef.current } : params,
            }).then((response) => response.data)}
            onCreate={() => { setCurrent(undefined); setOpen(true); }}
            onEdit={(row) => { setCurrent(row); setOpen(true); }}
            onDelete={async (row) => { await api.delete(`/users/${row.id}`); }}
          />
        </div>
      </div>
      <ModalForm
        title={current ? t('common.edit') : t('common.create')}
        open={open}
        width={wideModal.width}
        initialValues={current ?? { status: 'Enabled', ...(selectedDeptId != null ? { deptId: selectedDeptId } : {}) }}
        modalProps={{ destroyOnHidden: true, onCancel: () => setOpen(false), styles: { body: wideModal.bodyStyle } }}
        submitter={{
          render: (_, dom) => current ? [<Button key="reset" onClick={() => setPasswordOpen(true)}>{t('user.resetPassword')}</Button>, ...dom] : dom,
        }}
        onFinish={async (values) => {
          if (current?.id) {
            await api.put(`/users/${current.id}`, values);
            message.success(t('common.saved'));
            setOpen(false);
            actionRef.current?.reload();
            return true;
          }
          await api.post('/users', values);
          let pwd = defaultPassword;
          try {
            const response = await api.get<{ password: string }>('/users/default-password');
            if (response.data.password) {
              pwd = response.data.password;
              setDefaultPassword(pwd);
            }
          } catch {
            // fallback to cached defaultPassword
          }
          setOpen(false);
          actionRef.current?.reload();
          modal.success({
            title: t('common.saved'),
            content: t('user.createdDefaultPassword', { password: pwd }),
          });
          return true;
        }}
      >
        <SchemaFields
          pageCode="system:user"
          skip={['createTime', 'deptName', 'positionName']}
          trailing={(
            <FormCol wide>
              <ProFormSelect name="roleIds" label={t('user.roles')} mode="multiple" options={roles.map((role) => ({ label: `${role.name} · ${t('role.level')} ${role.level}`, value: role.id, disabled: role.level < roleFloor }))} />
            </FormCol>
          )}
          renderers={{
            deptId: (column: ColumnMeta) => (
              <ProFormTreeSelect name="deptId" label={column.label} disabled={!column.canEdit} fieldProps={{ treeData: depts as never, fieldNames: { label: 'name', value: 'id', children: 'children' }, treeDefaultExpandAll: true, allowClear: true, style: { width: '100%' } }} />
            ),
            positionId: (column: ColumnMeta) => (
              <ProFormSelect name="positionId" label={column.label} disabled={!column.canEdit} options={positions.map((item) => ({ label: item.name, value: item.id }))} />
            ),
            avatar: (column: ColumnMeta) => <AvatarField column={column} />,
          }}
        />
      </ModalForm>
      <ModalForm
        title={t('user.resetPassword')}
        open={passwordOpen}
        initialValues={{ password: defaultPassword }}
        modalProps={{ destroyOnHidden: true, onCancel: () => setPasswordOpen(false) }}
        onFinish={async (values) => {
          await api.put(`/users/${current?.id}/password`, values);
          message.success(t('common.saved'));
          setPasswordOpen(false);
          return true;
        }}
      >
        <ProFormText.Password name="password" label={t('common.newPassword')} rules={[{ required: true, min: 6 }]} />
      </ModalForm>
    </>
  );
}

function AvatarField({ column }: { column: ColumnMeta }) {
  const form = Form.useFormInstance();
  const avatar = Form.useWatch('avatar', form) as string | undefined;
  return (
    <>
      <ProFormText name="avatar" hidden />
      <Form.Item label={column.label}>
        <Upload
          disabled={!column.canEdit}
          accept="image/*"
          showUploadList={false}
          customRequest={async ({ file, onSuccess, onError }) => {
            try {
              const body = new FormData();
              body.append('file', file as File);
              const response = await api.post('/users/avatar', body);
              form.setFieldValue('avatar', response.data.url);
              onSuccess?.({});
            } catch (error) {
              onError?.(error as Error);
            }
          }}
        >
          <Avatar src={avatar || undefined} size={64} icon={<UserOutlined />} />
        </Upload>
      </Form.Item>
    </>
  );
}

function collectParentKeys<T extends { children?: T[] }>(list: T[], getKey: (item: T) => Key): Key[] {
  const keys: Key[] = [];
  for (const item of list) {
    if (item.children?.length) {
      keys.push(getKey(item));
      keys.push(...collectParentKeys(item.children, getKey));
    }
  }
  return keys;
}

function buildDeptTreeNodes(list: Dept[], keyword: string): DataNode[] {
  const text = keyword.trim().toLowerCase();
  return list.flatMap((item) => {
    const children = item.children?.length ? buildDeptTreeNodes(item.children, keyword) : [];
    const hit = !text || item.name.toLowerCase().includes(text);
    if (!hit && children.length === 0) return [];
    return [{ key: item.id, title: item.name, children }];
  });
}

function findDeptName(list: Dept[], id?: number): string | undefined {
  if (id == null) return undefined;
  for (const item of list) {
    if (item.id === id) return item.name;
    if (item.children?.length) {
      const child = findDeptName(item.children, id);
      if (child) return child;
    }
  }
  return undefined;
}

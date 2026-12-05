import { ModalForm } from '@ant-design/pro-components';
import { App } from 'antd';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import AdminTable, { type AdminTableRef } from '@/components/AdminTable';
import SchemaFields, { wideModal } from '@/components/SchemaFields';

type DictType = { id: number; name: string; code: string };

export default function DictPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const typesRef = useRef<AdminTableRef>(null);
  const dataRef = useRef<AdminTableRef>(null);
  const [typeOpen, setTypeOpen] = useState(false);
  const [dataOpen, setDataOpen] = useState(false);
  const [currentType, setCurrentType] = useState<Record<string, unknown>>();
  const [currentData, setCurrentData] = useState<Record<string, unknown>>();
  const [selected, setSelected] = useState<DictType>();
  const selectedRef = useRef<DictType | undefined>(undefined);
  selectedRef.current = selected;
  const didMountRef = useRef(false);

  useEffect(() => {
    if (!didMountRef.current) {
      didMountRef.current = true;
      return;
    }
    dataRef.current?.reload(true);
  }, [selected?.id]);

  return (
    <div className="dict-layout">
      <div>
        <AdminTable
          ref={typesRef}
          pageCode="system:dict"
          headerTitle={t('dict.title')}
          permissions={{ create: 'system:dict:add', edit: 'system:dict:edit', delete: 'system:dict:delete' }}
          request={async (params) => {
            const response = await api.get('/dicts/types', { params });
            if (selectedRef.current) {
              const items = (response.data.items ?? []) as DictType[];
              const matched = items.find((item) => Number(item.id) === selectedRef.current?.id);
              if (matched && (matched.name !== selectedRef.current.name || matched.code !== selectedRef.current.code)) {
                const updated = toDictType(matched);
                selectedRef.current = updated;
                setSelected(updated);
              }
            }
            return response.data;
          }}
          onCreate={() => { setCurrentType(undefined); setTypeOpen(true); }}
          onEdit={(row) => { setCurrentType(row); setTypeOpen(true); }}
          onDelete={async (row) => {
            await api.delete(`/dicts/types/${row.id}`);
            if (selected?.id === row.id) {
              selectedRef.current = undefined;
              setSelected(undefined);
            }
          }}
          activeRowKey={selected?.id}
          onRowClick={(row) => {
            const next = toDictType(row);
            selectedRef.current = next;
            setSelected(next);
          }}
        />
        <ModalForm
          title={currentType ? t('common.edit') : t('common.create')}
          open={typeOpen}
          width={wideModal.width}
          initialValues={currentType ?? { status: 'Enabled', sort: 100 }}
          modalProps={{ destroyOnHidden: true, onCancel: () => setTypeOpen(false), styles: { body: wideModal.bodyStyle } }}
          onFinish={async (values) => {
            if (currentType?.id) await api.put(`/dicts/types/${currentType.id}`, values);
            else await api.post('/dicts/types', values);
            message.success(t('common.saved'));
            setTypeOpen(false);
            typesRef.current?.reload();
            return true;
          }}
        >
          <SchemaFields pageCode="system:dict" />
        </ModalForm>
      </div>
      <div>
        <AdminTable
          ref={dataRef}
          pageCode="system:dict:data"
          headerTitle={selected ? `${t('dict.data')} · ${selected.name}` : t('dict.data')}
          permissions={{ create: 'system:dict:add', edit: 'system:dict:edit', delete: 'system:dict:delete' }}
          request={async (params) => {
            const dictTypeId = selectedRef.current?.id;
            if (!dictTypeId) return { items: [], total: 0 };
            const response = await api.get('/dicts/data', { params: { ...params, dictTypeId } });
            return response.data;
          }}
          onCreate={() => {
            if (!selectedRef.current) {
              message.warning(t('dict.pick'));
              return;
            }
            setCurrentData(undefined);
            setDataOpen(true);
          }}
          onEdit={(row) => { setCurrentData(row); setDataOpen(true); }}
          onDelete={async (row) => { await api.delete(`/dicts/data/${row.id}`); }}
        />
        <ModalForm
          title={currentData ? t('common.edit') : t('common.create')}
          open={dataOpen}
          width={wideModal.width}
          initialValues={currentData ?? { status: 'Enabled', sort: 100 }}
          modalProps={{ destroyOnHidden: true, onCancel: () => setDataOpen(false), styles: { body: wideModal.bodyStyle } }}
          onFinish={async (values) => {
            if (!selected) return false;
            const payload = { ...values, dictTypeId: selected.id };
            if (currentData?.id) await api.put(`/dicts/data/${currentData.id}`, payload);
            else await api.post('/dicts/data', payload);
            message.success(t('common.saved'));
            setDataOpen(false);
            dataRef.current?.reload();
            return true;
          }}
        >
          <SchemaFields pageCode="system:dict:data" />
        </ModalForm>
      </div>
    </div>
  );
}

function toDictType(row: Record<string, unknown>): DictType {
  return { id: Number(row.id), name: String(row.name || ''), code: String(row.code || '') };
}

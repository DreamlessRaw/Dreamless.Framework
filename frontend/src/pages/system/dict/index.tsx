import { ModalForm } from '@ant-design/pro-components';
import { App, Empty } from 'antd';
import { useRef, useState } from 'react';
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

  return (
    <div className="dict-layout">
      <div>
        <AdminTable
          ref={typesRef}
          pageCode="system:dict"
          headerTitle={t('dict.title')}
          permissions={{ create: 'system:dict:add', edit: 'system:dict:edit', delete: 'system:dict:delete' }}
          request={(params) => api.get('/dicts/types', { params }).then((response) => response.data)}
          onCreate={() => { setCurrentType(undefined); setTypeOpen(true); }}
          onEdit={(row) => { setCurrentType(row); setTypeOpen(true); }}
          onDelete={async (row) => {
            await api.delete(`/dicts/types/${row.id}`);
            if (selected?.id === row.id) setSelected(undefined);
          }}
          activeRowKey={selected?.id}
          onRowClick={(row) => setSelected({ id: Number(row.id), name: String(row.name || ''), code: String(row.code || '') })}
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
        {selected ? (
          <>
            <AdminTable
              ref={dataRef}
              key={selected.id}
              pageCode="system:dict:data"
              headerTitle={`${t('dict.data')} · ${selected.name}`}
              permissions={{ create: 'system:dict:add', edit: 'system:dict:edit', delete: 'system:dict:delete' }}
              request={(params) => api.get('/dicts/data', { params: { ...params, dictTypeId: selected.id } }).then((response) => response.data)}
              onCreate={() => { setCurrentData(undefined); setDataOpen(true); }}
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
          </>
        ) : <Empty description={t('dict.pick')} />}
      </div>
    </div>
  );
}

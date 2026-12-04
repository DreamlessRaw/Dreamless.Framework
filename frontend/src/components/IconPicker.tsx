import { AppstoreOutlined } from '@ant-design/icons';
import { Button, Empty, Input, Modal, Pagination, Segmented, Space, Tabs } from 'antd';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { antdIconGroups, iconfontIcons, renderIcon } from './icons';

type Props = {
  value?: string;
  onChange?: (value?: string) => void;
  disabled?: boolean;
};

type AntdStyle = 'outlined' | 'filled' | 'twoTone';
type TabKey = 'antd' | 'iconfont';

const PAGE_SIZE = 84;

export default function IconPicker({ value, onChange, disabled }: Props) {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const [tab, setTab] = useState<TabKey>('antd');
  const [antdStyle, setAntdStyle] = useState<AntdStyle>('outlined');
  const [query, setQuery] = useState('');
  const [page, setPage] = useState(1);

  const openModal = () => {
    const current = value?.trim() ?? '';
    if (current.startsWith('iconfont:') || current.startsWith('svg:')) {
      setTab('iconfont');
    } else {
      setTab('antd');
      if (current.endsWith('Filled')) setAntdStyle('filled');
      else if (current.endsWith('TwoTone')) setAntdStyle('twoTone');
      else setAntdStyle('outlined');
    }
    setQuery('');
    setPage(1);
    setOpen(true);
  };

  const selectIcon = (next: string) => {
    onChange?.(next);
    setOpen(false);
  };

  const filteredAntd = useMemo(() => {
    const list = antdIconGroups[antdStyle];
    const q = query.trim().toLowerCase();
    return q ? list.filter((name) => name.toLowerCase().includes(q)) : list;
  }, [antdStyle, query]);

  const pagedAntd = useMemo(() => {
    const start = (page - 1) * PAGE_SIZE;
    return filteredAntd.slice(start, start + PAGE_SIZE);
  }, [filteredAntd, page]);

  const filteredIconfont = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return iconfontIcons;
    return iconfontIcons.filter((item) => (
      item.label.toLowerCase().includes(q)
      || item.name.toLowerCase().includes(q)
      || item.value.toLowerCase().includes(q)
    ));
  }, [query]);

  return (
    <>
      <Space.Compact style={{ width: '100%' }}>
        <Input
          value={value ?? ''}
          onChange={(event) => onChange?.(event.target.value || undefined)}
          disabled={disabled}
          allowClear
          placeholder={t('icon.placeholder')}
          prefix={renderIcon(value) ?? <AppstoreOutlined style={{ opacity: 0.35 }} />}
        />
        <Button disabled={disabled} onClick={openModal}>{t('icon.pick')}</Button>
      </Space.Compact>
      <Modal
        title={t('icon.title')}
        open={open}
        width={760}
        footer={null}
        destroyOnHidden
        onCancel={() => setOpen(false)}
      >
        <Tabs
          activeKey={tab}
          onChange={(key) => {
            setTab(key as TabKey);
            setQuery('');
            setPage(1);
          }}
          items={[
            {
              key: 'antd',
              label: `${t('icon.antd')} (${antdIconGroups.outlined.length + antdIconGroups.filled.length + antdIconGroups.twoTone.length})`,
              children: (
                <>
                  <div className="icon-picker-toolbar">
                    <Segmented
                      value={antdStyle}
                      onChange={(next) => {
                        setAntdStyle(next as AntdStyle);
                        setPage(1);
                      }}
                      options={[
                        { label: `${t('icon.outlined')} (${antdIconGroups.outlined.length})`, value: 'outlined' },
                        { label: `${t('icon.filled')} (${antdIconGroups.filled.length})`, value: 'filled' },
                        { label: `${t('icon.twoTone')} (${antdIconGroups.twoTone.length})`, value: 'twoTone' },
                      ]}
                    />
                    <Input.Search
                      allowClear
                      value={query}
                      placeholder={t('icon.search')}
                      style={{ flex: 1, minWidth: 180 }}
                      onChange={(event) => {
                        setQuery(event.target.value);
                        setPage(1);
                      }}
                    />
                    <a href="https://ant.design/components/icon-cn" target="_blank" rel="noreferrer">{t('icon.antdDocs')}</a>
                  </div>
                  {pagedAntd.length > 0 ? (
                    <div className="icon-picker-grid">
                      {pagedAntd.map((name) => (
                        <button
                          key={name}
                          type="button"
                          title={name}
                          className={`icon-tile${value === name ? ' active' : ''}`}
                          onClick={() => selectIcon(name)}
                        >
                          <span className="icon-tile-glyph">{renderIcon(name)}</span>
                          <span className="icon-tile-label">{name.replace(/(Outlined|Filled|TwoTone)$/, '')}</span>
                        </button>
                      ))}
                    </div>
                  ) : (
                    <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('icon.empty')} />
                  )}
                  {filteredAntd.length > PAGE_SIZE ? (
                    <div className="icon-picker-footer">
                      <Pagination
                        size="small"
                        current={page}
                        pageSize={PAGE_SIZE}
                        total={filteredAntd.length}
                        showSizeChanger={false}
                        onChange={(nextPage) => setPage(nextPage)}
                      />
                    </div>
                  ) : null}
                </>
              ),
            },
            {
              key: 'iconfont',
              label: `${t('icon.iconfont')} (${iconfontIcons.length})`,
              children: (
                <>
                  <div className="icon-picker-toolbar">
                    <Input.Search
                      allowClear
                      value={query}
                      placeholder={t('icon.search')}
                      style={{ flex: 1, minWidth: 200 }}
                      onChange={(event) => setQuery(event.target.value)}
                    />
                    <a href="https://www.iconfont.cn/" target="_blank" rel="noreferrer">{t('icon.iconfontDocs')}</a>
                  </div>
                  <div className="icon-picker-hint">{t('icon.iconfontHint')}</div>
                  {filteredIconfont.length > 0 ? (
                    <div className="icon-picker-grid">
                      {filteredIconfont.map((item) => (
                        <button
                          key={item.value}
                          type="button"
                          title={`${item.label} (${item.value})`}
                          className={`icon-tile${value === item.value ? ' active' : ''}`}
                          onClick={() => selectIcon(item.value)}
                        >
                          <span className="icon-tile-glyph">{renderIcon(item.value)}</span>
                          <span className="icon-tile-label">{item.label}</span>
                        </button>
                      ))}
                    </div>
                  ) : (
                    <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('icon.empty')} />
                  )}
                </>
              ),
            },
          ]}
        />
      </Modal>
    </>
  );
}

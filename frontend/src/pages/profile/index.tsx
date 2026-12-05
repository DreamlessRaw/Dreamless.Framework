import { CameraOutlined, UserOutlined } from '@ant-design/icons';
import { App, Avatar, Button, Card, Col, DatePicker, Descriptions, Form, Input, Row, Select, Space, Spin, Tabs, Tag, Typography, Upload } from 'antd';
import dayjs from 'dayjs';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '@/api/client';
import { useAuth } from '@/auth/AuthContext';

type AccountProfile = {
  id: number;
  userName: string;
  nickName: string;
  tenantName: string;
  deptName?: string;
  positionName?: string;
  roleNames: string[];
  avatar?: string;
  employeeNo?: string;
  gender?: string;
  birthday?: string;
  hireDate?: string;
  address?: string;
  email?: string;
  phone?: string;
  remark?: string;
};

export default function ProfilePage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const { reloadProfile } = useAuth();
  const [form] = Form.useForm();
  const [passwordForm] = Form.useForm();
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [passwordSaving, setPasswordSaving] = useState(false);
  const [account, setAccount] = useState<AccountProfile>();
  const avatar = Form.useWatch('avatar', form) as string | undefined;

  useEffect(() => {
    void api.get<AccountProfile>('/auth/account').then((response) => {
      const data = response.data;
      setAccount(data);
      form.setFieldsValue({
        ...data,
        birthday: data.birthday ? dayjs(data.birthday) : undefined,
      });
    }).finally(() => setLoading(false));
  }, [form]);

  if (loading) {
    return <Spin style={{ margin: 80 }} />;
  }

  return (
    <Row gutter={[16, 16]}>
      <Col xs={24} lg={8}>
        <Card>
          <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', textAlign: 'center', gap: 10, paddingBottom: 16 }}>
            <Upload
              accept="image/*"
              showUploadList={false}
              customRequest={async ({ file, onSuccess, onError }) => {
                try {
                  const body = new FormData();
                  body.append('file', file as File);
                  const response = await api.post<{ url: string }>('/auth/avatar', body);
                  form.setFieldValue('avatar', response.data.url);
                  message.success(t('profile.avatarUploaded'));
                  onSuccess?.({});
                } catch (error) {
                  onError?.(error as Error);
                }
              }}
            >
              <div style={{ cursor: 'pointer', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 8 }}>
                <Avatar src={avatar || undefined} size={88} icon={<UserOutlined />} />
                <Button size="small" icon={<CameraOutlined />}>{t('profile.changeAvatar')}</Button>
              </div>
            </Upload>
            <div>
              <Typography.Title level={5} style={{ margin: 0 }}>{account?.nickName}</Typography.Title>
              <Typography.Text type="secondary">@{account?.userName}</Typography.Text>
            </div>
          </div>
          <Descriptions column={1} size="small" styles={{ label: { width: 92 } }}>
            <Descriptions.Item label={t('profile.tenant')}>{account?.tenantName || '-'}</Descriptions.Item>
            <Descriptions.Item label={t('profile.dept')}>{account?.deptName || '-'}</Descriptions.Item>
            <Descriptions.Item label={t('profile.position')}>{account?.positionName || '-'}</Descriptions.Item>
            <Descriptions.Item label={t('profile.employeeNo')}>{account?.employeeNo || '-'}</Descriptions.Item>
            <Descriptions.Item label={t('profile.hireDate')}>
              {account?.hireDate ? dayjs(account.hireDate).format('YYYY-MM-DD') : '-'}
            </Descriptions.Item>
            <Descriptions.Item label={t('profile.roles')}>
              {account?.roleNames?.length ? (
                <Space size={[4, 4]} wrap>
                  {account.roleNames.map((role) => <Tag key={role} color="blue" style={{ marginInlineEnd: 0 }}>{role}</Tag>)}
                </Space>
              ) : '-'}
            </Descriptions.Item>
          </Descriptions>
        </Card>
      </Col>
      <Col xs={24} lg={16}>
        <Card title={t('profile.title')}>
          <Tabs
            items={[
              {
                key: 'basic',
                label: t('profile.basic'),
                children: (
                  <Form
                    form={form}
                    layout="vertical"
                    onFinish={async (values) => {
                      setSaving(true);
                      try {
                        const response = await api.put<AccountProfile>('/auth/profile', {
                          ...values,
                          birthday: values.birthday ? dayjs(values.birthday).format('YYYY-MM-DD') : null,
                        });
                        setAccount(response.data);
                        await reloadProfile();
                        message.success(t('common.saved'));
                      } finally {
                        setSaving(false);
                      }
                    }}
                  >
                    <Form.Item name="avatar" hidden><Input /></Form.Item>
                    <Row gutter={16}>
                      <Col xs={24} sm={12}>
                        <Form.Item name="nickName" label={t('profile.nickName')} rules={[{ required: true, whitespace: true, max: 64 }]}>
                          <Input maxLength={64} />
                        </Form.Item>
                      </Col>
                      <Col xs={24} sm={12}>
                        <Form.Item name="gender" label={t('profile.gender')}>
                          <Select
                            allowClear
                            options={[
                              { value: 'Male', label: t('profile.genderMale') },
                              { value: 'Female', label: t('profile.genderFemale') },
                              { value: 'Unknown', label: t('profile.genderUnknown') },
                            ]}
                          />
                        </Form.Item>
                      </Col>
                      <Col xs={24} sm={12}>
                        <Form.Item name="phone" label={t('profile.phone')} rules={[{ max: 32 }]}>
                          <Input maxLength={32} />
                        </Form.Item>
                      </Col>
                      <Col xs={24} sm={12}>
                        <Form.Item name="email" label={t('profile.email')} rules={[{ type: 'email' }, { max: 128 }]}>
                          <Input maxLength={128} />
                        </Form.Item>
                      </Col>
                      <Col xs={24} sm={12}>
                        <Form.Item name="birthday" label={t('profile.birthday')}>
                          <DatePicker style={{ width: '100%' }} />
                        </Form.Item>
                      </Col>
                      <Col xs={24} sm={12}>
                        <Form.Item name="address" label={t('profile.address')} rules={[{ max: 200 }]}>
                          <Input maxLength={200} />
                        </Form.Item>
                      </Col>
                    </Row>
                    <Form.Item name="remark" label={t('profile.remark')} rules={[{ max: 500 }]}>
                      <Input.TextArea rows={3} maxLength={500} />
                    </Form.Item>
                    <Button type="primary" htmlType="submit" loading={saving}>{t('common.save')}</Button>
                  </Form>
                ),
              },
              {
                key: 'password',
                label: t('common.password'),
                children: (
                  <Form
                    form={passwordForm}
                    layout="vertical"
                    style={{ maxWidth: 420 }}
                    onFinish={async (values) => {
                      setPasswordSaving(true);
                      try {
                        await api.put('/auth/password', {
                          oldPassword: values.oldPassword,
                          newPassword: values.newPassword,
                        });
                        passwordForm.resetFields();
                        message.success(t('common.saved'));
                      } finally {
                        setPasswordSaving(false);
                      }
                    }}
                  >
                    <Form.Item name="oldPassword" label={t('common.oldPassword')} rules={[{ required: true }]}>
                      <Input.Password />
                    </Form.Item>
                    <Form.Item name="newPassword" label={t('common.newPassword')} rules={[{ required: true, min: 6 }]}>
                      <Input.Password />
                    </Form.Item>
                    <Form.Item
                      name="confirmPassword"
                      label={t('profile.confirmPassword')}
                      dependencies={['newPassword']}
                      rules={[
                        { required: true },
                        ({ getFieldValue }) => ({
                          validator(_, value) {
                            if (!value || getFieldValue('newPassword') === value) return Promise.resolve();
                            return Promise.reject(new Error(t('profile.passwordMismatch')));
                          },
                        }),
                      ]}
                    >
                      <Input.Password />
                    </Form.Item>
                    <Button type="primary" htmlType="submit" loading={passwordSaving}>{t('common.save')}</Button>
                  </Form>
                ),
              },
            ]}
          />
        </Card>
      </Col>
    </Row>
  );
}

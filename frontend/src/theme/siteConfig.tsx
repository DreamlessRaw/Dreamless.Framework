import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api } from '@/api/client';

export type SiteConfig = {
  siteName: string;
  siteSubtitle: string;
  siteLogo?: string | null;
  siteFavicon?: string | null;
  copyright?: string | null;
};

type SiteConfigContextValue = SiteConfig & {
  reloadSiteConfig: (tenantCode?: string) => Promise<void>;
};

const defaultSiteConfig: SiteConfig = {
  siteName: 'Dreamless',
  siteSubtitle: '',
  siteLogo: null,
  siteFavicon: null,
  copyright: null,
};

const SiteConfigContext = createContext<SiteConfigContextValue>({
  ...defaultSiteConfig,
  reloadSiteConfig: async () => {},
});

export function SiteConfigProvider({ children }: { children: ReactNode }) {
  const [config, setConfig] = useState<SiteConfig>(defaultSiteConfig);

  const reloadSiteConfig = useCallback(async (tenantCode?: string) => {
    try {
      const hasToken = !!localStorage.getItem('access_token');
      const response = hasToken && !tenantCode
        ? await api.get<SiteConfig>('/configs/site')
        : await api.get<SiteConfig>('/configs/public', { params: tenantCode ? { tenantCode } : undefined });
      setConfig({
        siteName: response.data.siteName || 'Dreamless',
        siteSubtitle: response.data.siteSubtitle || '',
        siteLogo: response.data.siteLogo || null,
        siteFavicon: response.data.siteFavicon || null,
        copyright: response.data.copyright || null,
      });
    } catch {
      /* 保留默认站点配置 */
    }
  }, []);

  useEffect(() => {
    void reloadSiteConfig();
    const onLogout = () => {
      void reloadSiteConfig('default');
    };
    window.addEventListener('dreamless:logout', onLogout);
    return () => window.removeEventListener('dreamless:logout', onLogout);
  }, [reloadSiteConfig]);

  useEffect(() => {
    document.title = config.siteName || 'Dreamless';
  }, [config.siteName]);

  useEffect(() => {
    const id = 'dreamless-favicon';
    const existing = document.getElementById(id) as HTMLLinkElement | null;
    if (!config.siteFavicon) {
      existing?.remove();
      return;
    }
    const link = existing ?? document.createElement('link');
    link.id = id;
    link.rel = 'icon';
    link.href = config.siteFavicon;
    if (!existing) document.head.appendChild(link);
  }, [config.siteFavicon]);

  return (
    <SiteConfigContext.Provider value={{ ...config, reloadSiteConfig }}>
      {children}
    </SiteConfigContext.Provider>
  );
}

export function useSiteConfig() {
  return useContext(SiteConfigContext);
}

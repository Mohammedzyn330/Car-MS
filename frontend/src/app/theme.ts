import type { ThemeConfig } from 'antd'

/** Forest green carries white text; the brighter emerald is only for icons and highlights, because text on it is faint. */
const forest = '#064e3b'
const emerald = '#10b981'
const slate = '#1e293b'
const mint = '#ecfdf5'

export const theme: ThemeConfig = {
  token: {
    colorPrimary: forest,
    colorSuccess: '#059669',
    colorSuccessBg: '#d1fae5',
    colorSuccessBorder: '#a7f3d0',
    colorError: '#c81e1e', // The usual red is too light to read in the sun.
    colorLink: '#047857',
    colorText: slate,
    colorTextHeading: '#0f172a',
    colorTextDescription: '#475569', // Help text must be easy to read.
    colorTextPlaceholder: '#64748b',
    colorBorder: '#cbd5e1',
    colorBorderSecondary: '#e2e8f0',
    colorBgLayout: 'transparent',
    borderRadius: 12,
    borderRadiusLG: 16,
    fontSize: 16,
    controlHeightLG: 52,
    fontFamily: "'Segoe UI Variable Text', 'Segoe UI', system-ui, -apple-system, Tahoma, Arial, sans-serif",
    boxShadowTertiary: '0 1px 2px rgb(15 23 42 / 4%), 0 8px 24px rgb(6 78 59 / 6%)',
  },
  components: {
    Button: { primaryShadow: '0 6px 16px rgb(6 78 59 / 22%)', defaultShadow: 'none' },
    Input: { activeBorderColor: emerald, hoverBorderColor: emerald, activeShadow: '0 0 0 4px rgb(16 185 129 / 18%)' },
    Menu: {
      itemBg: 'transparent', itemSelectedBg: '#d1fae5', itemSelectedColor: forest, itemHoverBg: mint, itemHeight: 44,
      itemBorderRadius: 12, groupTitleColor: '#475569', groupTitleFontSize: 14,
    },
    Layout: { headerBg: 'transparent', siderBg: 'transparent' },
    Segmented: { trackBg: mint, itemColor: slate, itemSelectedBg: '#fff', itemSelectedColor: forest },
    Descriptions: { labelColor: '#475569' },
    Table: { headerBg: '#f6fdf9', rowHoverBg: '#f6fdf9', headerColor: '#334155' },
  },
}

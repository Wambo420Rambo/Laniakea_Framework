// @ts-check

/** @type {import('@docusaurus/plugin-content-docs').SidebarsConfig} */
const sidebars = {
  docs: [
    'intro',
    {
      type: 'category',
      label: 'Getting started',
      collapsed: false,
      items: [
        'getting-started/installation',
        'getting-started/first-menu',
        'getting-started/bepinex',
        'getting-started/faq',
        {
          type: 'category',
          label: 'Samples',
          link: {type: 'doc', id: 'getting-started/samples'},
          items: ['getting-started/sample-astra', 'getting-started/sample-wayfinder'],
        },
        'getting-started/made-with',
      ],
    },
    {
      type: 'category',
      label: 'Components',
      collapsed: false,
      // No link: clicking "Components" only opens or closes the category.
      items: [
        {type: 'doc', id: 'components/index', label: 'Overview'},
        {
          type: 'category',
          label: 'Structure',
          items: ['components/page', 'components/tab', 'components/section', 'components/separator', 'components/nested'],
        },
        {
          type: 'category',
          label: 'Values',
          items: [
            'components/toggle',
            'components/slider',
            'components/number',
            'components/dropdown',
            'components/keybind',
            'components/color',
            'components/text',
            'components/textlist',
            'components/date',
            'components/time',
            'components/volume',
          ],
        },
        {
          type: 'category',
          label: 'Read-only and actions',
          items: ['components/progress', 'components/label', 'components/button'],
        },
        {
          type: 'category',
          label: 'Composites',
          items: ['components/picture', 'components/zonepicker', 'components/listof', 'components/profile'],
        },
      ],
    },
    {
      type: 'category',
      label: 'Custom components',
      items: ['custom-components/overview', 'custom-components/extension-api'],
    },
    {
      type: 'category',
      label: 'Menu features',
      items: [
        'features/menu-app',
        'features/options',
        'features/saving',
        'features/share-codes',
        'features/saving-recovery',
        'features/themes',
        'features/icons',
        'features/notifications',
        'features/log',
        'features/panels',
        'features/code-pages',
        'features/custom-layouts',
        'features/search-undo-reset',
        'features/errors-and-lifecycle',
        'features/shipping',
        'features/performance',
        'features/security',
        'features/runtime-identity',
      ],
    },
    {
      type: 'category',
      label: 'Laniakea.Bridge',
      items: ['bridge/overview', 'bridge/laniakea-link', 'bridge/laniakea-bridge', 'bridge/wire-protocol'],
    },
    {
      type: 'category',
      label: 'Architecture',
      items: ['architecture/overview', 'architecture/rendering', 'architecture/thread-model', 'architecture/threat-model', 'architecture/decisions'],
    },
    {
      type: 'category',
      label: 'API reference',
      items: ['api/laniakea', 'api/laniakea-bridge', 'api/coverage'],
    },
  ],
};

module.exports = sidebars;

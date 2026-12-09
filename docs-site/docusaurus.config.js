// @ts-check
const laniakeaCode = require('./src/prism/laniakeaThemes');

/** The Laniakea UI version these docs describe. Keep in step with Directory.Build.props. */
const laniakeaVersion = '1.0.1';

/** @type {import('@docusaurus/types').Config} */
const config = {
  title: 'Laniakea UI',
  tagline: 'Modding Overlay for Singleplayer Games.',
  url: 'https://wambo420rambo.github.io',
  baseUrl: '/Laniakea_Framework/',
  favicon: 'img/favicon.ico',
  onBrokenLinks: 'throw',
  markdown: {
    mermaid: true,
    hooks: {onBrokenMarkdownLinks: 'throw'},
  },
  i18n: {defaultLocale: 'en', locales: ['en']},
  customFields: {laniakeaVersion},

  presets: [
    [
      'classic',
      /** @type {import('@docusaurus/preset-classic').Options} */
      ({
        docs: {
          routeBasePath: '/',
          sidebarPath: './sidebars.js',
        },
        blog: false,
        theme: {customCss: './src/css/custom.css'},
      }),
    ],
  ],

  themes: [
    '@docusaurus/theme-mermaid',
    [
      // Offline search: the index is built with the site, no outside service.
      '@easyops-cn/docusaurus-search-local',
      {
        hashed: true,
        indexBlog: false,
        docsRouteBasePath: '/',
        language: ['en'],
        highlightSearchTermsOnTargetPage: true,
        explicitSearchResultPath: true,
        searchResultLimits: 10,
        searchBarShortcutHint: true,
      },
    ],
  ],
  clientModules: ['./src/clientModules/d3Transition.js'],


  themeConfig:
    /** @type {import('@docusaurus/preset-classic').ThemeConfig} */
    ({
      colorMode: {defaultMode: 'dark', respectPrefersColorScheme: false},
      navbar: {
        title: 'Laniakea UI',
        logo: {alt: 'Laniakea UI', src: 'img/icon.png'},
        items: [
          {type: 'docSidebar', sidebarId: 'docs', position: 'left', label: 'Docs'},
          {to: '/showcase', label: 'Showcase', position: 'left'},
          {type: 'html', position: 'right', value: `<span class="laniakea-version">v${laniakeaVersion}</span>`},
        ],
      },
      footer: {
        style: 'dark',
        copyright: `Laniakea UI ${laniakeaVersion} · MIT`,
      },
      mermaid: {
        theme: {light: 'base', dark: 'base'},
        options: {
          fontFamily: "Inter, 'Segoe UI', system-ui, sans-serif",
          fontSize: 16,
          themeVariables: {
            darkMode: true,
            fontSize: '17px',
            background: 'transparent',
            primaryColor: '#2a2450',
            primaryTextColor: '#f1f0ff',
            primaryBorderColor: '#8f7dff',
            secondaryColor: '#173a33',
            secondaryTextColor: '#e9fff8',
            secondaryBorderColor: '#4fd6a4',
            tertiaryColor: '#3a1c2e',
            tertiaryTextColor: '#ffe9f3',
            tertiaryBorderColor: '#ff7eb6',
            lineColor: '#b4a8ff',
            textColor: '#9a9ab8',
            clusterBkg: 'rgba(124,107,255,0.08)',
            clusterBorder: '#8f7dff',
            edgeLabelBackground: '#1b1b26',
            actorBkg: '#2a2450',
            actorBorder: '#8f7dff',
            actorTextColor: '#f1f0ff',
            actorLineColor: '#6c6c8a',
            signalColor: '#b4a8ff',
            signalTextColor: '#9a9ab8',
            noteBkgColor: '#3a3418',
            noteTextColor: '#fff6d8',
            noteBorderColor: '#ffcb6b',
            labelBoxBkgColor: '#173a33',
            labelBoxBorderColor: '#4fd6a4',
            labelTextColor: '#e9fff8',
            loopTextColor: '#7fdbca',
          },
        },
      },
      prism: {
        theme: laniakeaCode.light,
        darkTheme: laniakeaCode.dark,
        additionalLanguages: ['csharp', 'powershell', 'json', 'bash'],
      },
    }),
};

module.exports = config;

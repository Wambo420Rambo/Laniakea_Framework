// Swizzled from @docusaurus/theme-classic 3.10.2: loads the extra languages,
// then teaches the C# grammar the tokens Rider colours (see src/prism/csharpRider.js).
import siteConfig from '@generated/docusaurus.config';
import extendCsharp from '@site/src/prism/csharpRider';

export default function prismIncludeLanguages(PrismObject) {
  const {
    themeConfig: {prism},
  } = siteConfig;
  const {additionalLanguages} = prism;
  const PrismBefore = globalThis.Prism;
  globalThis.Prism = PrismObject;
  additionalLanguages.forEach((lang) => {
    if (lang === 'php') {
      // eslint-disable-next-line global-require
      require('prismjs/components/prism-markup-templating.js');
    }
    // eslint-disable-next-line global-require, import/no-dynamic-require
    require(`prismjs/components/prism-${lang}`);
  });
  extendCsharp(PrismObject);
  delete globalThis.Prism;
  if (typeof PrismBefore !== 'undefined') {
    globalThis.Prism = PrismObject;
  }
}

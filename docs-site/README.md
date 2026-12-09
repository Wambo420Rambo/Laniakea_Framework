# Laniakea UI docs site

The Docusaurus site for Laniakea. The pages live in `docs/`; the sidebar order is in `sidebars.js`.

```powershell
cd docs-site
npm install
npm start          # live preview at http://localhost:3000
npm run build      # static site in build/
```

Needs Node.js 20 or newer. The Laniakea UI version shown on the site is `laniakeaVersion` in `docusaurus.config.js`.

`build/` and `.docusaurus/` are generated and ignored. Do not publish a local
build: the CI workflow builds from a clean checkout, which keeps local absolute
paths out of the static files.

Style rules for every page, demo and diagram: [DOCS-STYLE.md](./DOCS-STYLE.md).

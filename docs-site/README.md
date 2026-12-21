# Laniakea UI docs site

The Docusaurus site for Laniakea. The pages live in `docs/`; the sidebar order is in `sidebars.js`.

```powershell
cd docs-site
npm ci
npm start          # live preview at http://localhost:3000/Laniakea_Framework/
npm run build      # static site in build/
```

Use Node.js 22.12 or newer (CI uses the latest 22). `laniakeaVersion` in
`docusaurus.config.js` is the version this checkout documents.
`stable-version.txt` is the version already available on NuGet.

Publishing a release tag alone does not update the site's stable badge. Once
the new packages are available on NuGet:

1. Update `stable-version.txt` and check the package pins and version labels
   in Installation, Your first menu, and the rest of the site.
2. Run `./tests/package-smoke.ps1 -PublicFeed` on Windows from the repository
   root, and `npm run build` from `docs-site/`. The package check downloads the
   exact three published packages and runs a headless menu and Bridge round trip
   in separate processes. It does not start a game.
3. Merge the docs update to `main`. Pages deploys only after the public package
   check and the site build both pass.

`build/` and `.docusaurus/` are generated and ignored. Do not publish a local
build: the CI workflow builds from a clean checkout, which keeps local absolute
paths out of the static files.

Style rules for every page, demo and diagram: [DOCS-STYLE.md](./DOCS-STYLE.md).

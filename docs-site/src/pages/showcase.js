import React from 'react';
import Layout from '@theme/Layout';
import Link from '@docusaurus/Link';
import Showcase from '@site/src/components/Showcase';

export default function ShowcasePage() {
  return (
    <Layout title="Showcase" description="A working copy of a Laniakea UI menu with every control, icon and built-in page.">
      <main className="container margin-vert--lg showcase-page">
        <h1>Showcase</h1>
        <p>
          This is a working copy of a Laniakea UI menu, drawn in the browser with the
          same colours and sizes. Every control, icon and built-in page is in it.
          Click through the sidebar, press <kbd>Ctrl</kbd>+<kbd>K</kbd> to search,
          <kbd>Insert</kbd> to hide and show the menu, and <kbd>F1</kbd> to flip ESP.
          Below the menu is the C# that builds the page you have open.
        </p>
        <p>
          To learn from complete samples with their whole source, see{' '}
          <Link to="/getting-started/sample-astra">Astra</Link> and{' '}
          <Link to="/getting-started/sample-wayfinder">Wayfinder</Link>.
        </p>
        <Showcase />
      </main>
    </Layout>
  );
}

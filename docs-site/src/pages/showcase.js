import React from 'react';
import Layout from '@theme/Layout';
import Link from '@docusaurus/Link';
import Showcase from '@site/src/components/Showcase';
import {BridgeDemo} from '@site/src/components/BridgeDemo';
import BridgeExamples from '@site/src/components/BridgeExamples';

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
          Try the sample menus in{' '}
          <Link to="/getting-started/sample-astra">Astra</Link> and{' '}
          <Link to="/getting-started/sample-wayfinder">Wayfinder</Link>, or
          see how <Link to="/getting-started/made-with">CloverMod and Bloodshed Mod Menu</Link>{' '}
          draw their own layouts.
        </p>
        <p>
          This browser preview does not open a game or connect over a Windows named pipe.
          For the native keyboard navigation switch, see the{' '}
          <Link to="/getting-started/installation#2-create-a-project">1.3.1 preview template</Link>.
          Want to see the menu and game talk? <a href="#bridge-demo">Try the Bridge demo</a>.
        </p>
        <Showcase />
        <section id="bridge-demo" className="margin-top--xl" aria-labelledby="bridge-demo-title">
          <h2 id="bridge-demo-title">Bridge demo</h2>
          <p>
            Switch on <strong>Log test</strong> or set an exact <strong>Speed</strong> below.
            Each changed value produces one message. Disconnect to see the game fall back to
            <strong> Off</strong> and <strong>1×</strong>. This is a browser simulation, not a Windows pipe.
          </p>
          <BridgeDemo />
          <h3 id="bridge-code">C# behind the demo</h3>
          <BridgeExamples />
          <p className="margin-top--md">
            <Link to="/bridge/overview#connect-the-menu-and-the-plugin">See the matching C#</Link>
            {' · '}
            <Link to="/bridge/overview#try-the-windows-playground">Try the real Windows Playground</Link>
          </p>
        </section>
      </main>
    </Layout>
  );
}

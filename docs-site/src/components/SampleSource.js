// The real C# files of samples/Laniakea.Customization.Sample, read when the site
// is built. An excerpt whose first or last line is gone from the file fails the
// build, so the docs can't show code the sample no longer has.
import React from 'react';
import Link from '@docusaurus/Link';
import useDocusaurusContext from '@docusaurus/useDocusaurusContext';
import CodeBlock from '@theme/CodeBlock';
import Tabs from '@theme/Tabs';
import TabItem from '@theme/TabItem';

const sample = 'samples/Laniakea.Customization.Sample';
const files = require.context('../../../samples/Laniakea.Customization.Sample', true, /^\.\/(?!bin\/|obj\/).*\.cs$/);

function read(file) {
  const source = files(`./${file}`);
  return (source.default ?? source).replace(/^﻿/, '').replace(/\r\n/g, '\n').trimEnd();
}

function excerpt(file, from, to) {
  const lines = read(file).split('\n');
  const first = lines.findIndex((l) => l.includes(from));
  if (first < 0) throw new Error(`${file} has no line with "${from}"`);
  const length = lines.slice(first).findIndex((l) => l.includes(to));
  if (length < 0) throw new Error(`${file} has no line with "${to}" after "${from}"`);
  const part = lines.slice(first, first + length + 1);
  const indent = Math.min(...part.filter((l) => l.trim()).map((l) => l.match(/^ */)[0].length));
  return part.map((l) => l.slice(indent)).join('\n');
}

/** A link to one file (or, without `file`, the whole folder) of the sample on GitHub. */
export function SampleLink({file, children}) {
  const {repositoryUrl} = useDocusaurusContext().siteConfig.customFields;
  if (file?.endsWith('.cs')) files.resolve(`./${file}`); // throws when the file is gone
  return <Link href={file ? `${repositoryUrl}/blob/main/${sample}/${file}` : `${repositoryUrl}/tree/main/${sample}`}>{children ?? <code>{file}</code>}</Link>;
}

/** A sample file, or the lines from the first one with `from` to the next one with `to`. */
export function SampleSource({file, from, to}) {
  const part = from !== undefined;
  return (
    <div className="margin-bottom--md">
      <CodeBlock language="csharp" title={part ? `${file} (excerpt)` : file}>
        {part ? excerpt(file, from, to) : read(file)}
      </CodeBlock>
      <small>
        <SampleLink file={file}>{part ? 'Open the complete file on GitHub' : 'Open this file on GitHub'}</SampleLink>
      </small>
    </div>
  );
}

/** Several whole files behind tabs: the code of the page that is open in a live menu. */
export function SampleFiles({page, sources}) {
  return (
    <>
      <p>
        <b>C# for the “{page}” page</b>
      </p>
      <Tabs key={page}>
        {sources.map((file) => (
          <TabItem key={file} value={file} label={file.split('/').pop()}>
            <SampleSource file={file} />
          </TabItem>
        ))}
      </Tabs>
    </>
  );
}

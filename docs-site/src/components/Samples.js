import React, {useEffect, useRef, useState} from 'react';
import Link from '@docusaurus/Link';
import useBaseUrl from '@docusaurus/useBaseUrl';
import styles from './Samples.module.css';

/**
 * Building blocks for the Samples page (docs/getting-started/samples.mdx).
 *
 * Screenshots live in static/img/samples/. A screenshot that is not there yet
 * shows a placeholder with its file name instead of a broken image, so the
 * page builds before every picture has been taken.
 */

function useImage(file) {
  const src = useBaseUrl(`/img/samples/${file}`);
  const ref = useRef(null);
  const [missing, setMissing] = useState(false);
  useEffect(() => {
    // The image may have failed before React hydrated and attached onError.
    const img = ref.current;
    if (img && img.complete && img.naturalWidth === 0) setMissing(true);
  }, []);
  return {src, ref, missing, onError: () => setMissing(true)};
}

function Placeholder({file, label}) {
  return (
    <div className={styles.placeholder} role="img" aria-label={`Screenshot missing: ${label}`}>
      <span className={styles.placeholderIcon} aria-hidden>
        ▢
      </span>
      <span className={styles.placeholderTitle}>Screenshot coming</span>
      <code className={styles.placeholderFile}>static/img/samples/{file}</code>
    </div>
  );
}

/** One screenshot in a frame, with a caption. Click opens it full size. */
export function SampleShot({file, alt, caption}) {
  const {src, ref, missing, onError} = useImage(file);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    if (!open) return undefined;
    const onKey = (e) => e.key === 'Escape' && setOpen(false);
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open]);

  return (
    <figure className={styles.shot}>
      <div className={styles.shotFrame}>
        <div className={styles.shotBar} aria-hidden>
          <span />
          <span />
          <span />
          <em>{file}</em>
        </div>
        {missing ? (
          <Placeholder file={file} label={alt} />
        ) : (
          <button type="button" className={styles.shotButton} onClick={() => setOpen(true)} title="Show full size">
            <img ref={ref} src={src} alt={alt} loading="lazy" onError={onError} />
          </button>
        )}
      </div>
      {caption && <figcaption>{caption}</figcaption>}
      {open && (
        <div className={styles.lightbox} onClick={() => setOpen(false)} role="dialog" aria-label={alt}>
          <img src={src} alt={alt} />
          <span className={styles.lightboxHint}>Esc or click to close</span>
        </div>
      )}
    </figure>
  );
}

/** Two screenshots side by side (one column on narrow screens). */
export function ShotPair({children}) {
  return <div className={styles.pair}>{children}</div>;
}

/** The card grid at the top of the page. */
export function SampleGrid({children}) {
  return <div className={styles.grid}>{children}</div>;
}

const kindLabel = {
  menu: 'Menu',
  bridge: 'Bridge',
  game: 'Game side',
  host: 'Own window',
};

/** One sample in the grid: thumbnail, name, kinds, one line on what it shows. */
export function SampleCard({title, to, file, kinds = [], children}) {
  const {src, ref, missing, onError} = useImage(file || 'none.png');
  return (
    <Link to={to} className={styles.card}>
      <div className={styles.thumb}>
        {!file || missing ? (
          <div className={styles.thumbEmpty} aria-hidden>
            <span>{'>_'}</span>
          </div>
        ) : (
          <img ref={ref} src={src} alt="" loading="lazy" onError={onError} />
        )}
      </div>
      <div className={styles.cardBody}>
        <div className={styles.kinds}>
          {kinds.map((k) => (
            <span key={k} className={`${styles.kind} ${styles[`kind_${k}`]}`}>
              {kindLabel[k] ?? k}
            </span>
          ))}
        </div>
        <strong className={styles.cardTitle}>{title}</strong>
        <span className={styles.cardText}>{children}</span>
      </div>
    </Link>
  );
}

/** A short "Things to try" list in a tinted box. */
export function TryList({children}) {
  return (
    <div className={styles.try}>
      <span className={styles.tryTitle}>Things to try</span>
      {children}
    </div>
  );
}

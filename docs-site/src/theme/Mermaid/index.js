// Wraps Docusaurus' Mermaid diagram with a fullscreen button. The diagram is an
// SVG, so the fullscreen view is a copy of the same SVG scaled to the screen;
// Esc or a click outside closes it.
import React, {useEffect, useRef, useState} from 'react';
import Mermaid from '@theme-original/Mermaid';

export default function MermaidWithFullscreen(props) {
  const box = useRef(null);
  const [svg, setSvg] = useState(null);

  useEffect(() => {
    if (!svg) return undefined;
    const key = (e) => e.key === 'Escape' && setSvg(null);
    window.addEventListener('keydown', key);
    document.body.style.overflow = 'hidden';
    return () => {
      window.removeEventListener('keydown', key);
      document.body.style.overflow = '';
    };
  }, [svg]);

  const open = () => {
    const el = box.current?.querySelector('.docusaurus-mermaid-container svg');
    if (el) setSvg(el.outerHTML);
  };

  return (
    <div className="vd-diagram" ref={box}>
      <button type="button" className="vd-diagram-button" onClick={open} title="Show fullscreen">
        <svg viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" strokeWidth="1.6">
          <path d="M2 6V2h4M10 2h4v4M14 10v4h-4M6 14H2v-4" />
        </svg>
        Fullscreen
      </button>
      <Mermaid {...props} />
      {svg && (
        <div className="vd-diagram-overlay" onClick={() => setSvg(null)} role="dialog" aria-modal="true">
          <button type="button" className="vd-diagram-close" onClick={() => setSvg(null)} aria-label="Close">
            ✕
          </button>
          <div className="vd-diagram-full" onClick={(e) => e.stopPropagation()} dangerouslySetInnerHTML={{__html: svg}} />
        </div>
      )}
    </div>
  );
}

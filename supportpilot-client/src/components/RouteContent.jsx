import { useEffect, useRef } from 'react';

// Runs after a lazy page commits, rather than focusing its temporary fallback.
export default function RouteContent({ children }) {
  const content = useRef(null);
  useEffect(() => {
    const heading = content.current?.querySelector('h1');
    if (heading) {
      document.title = `${heading.textContent} | OpsPilot`;
      heading.setAttribute('tabindex', '-1');
      heading.focus({ preventScroll: true });
    }
    const scrollRegion = content.current?.querySelector('.page-scroll');
    if (scrollRegion) { scrollRegion.scrollTop = 0; scrollRegion.scrollLeft = 0; }
    else window.scrollTo({ top: 0, left: 0, behavior: 'instant' });
  }, []);
  return <div ref={content} className="route-content">{children}</div>;
}

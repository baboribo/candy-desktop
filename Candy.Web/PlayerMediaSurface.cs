namespace Candy.Web;

/// <summary>Frames the existing official player in Candy's small media viewport.</summary>
internal static class PlayerMediaSurface
{
    public const string Install = """
        (() => {
          if (window !== window.top || location.origin !== 'https://music.youtube.com' || window.__candyMediaSurface) return;
          const mode = 'data-candy-compact-media';
          const root = 'data-candy-media-root';
          const path = 'data-candy-media-path';
          let observer = null, style = null, current = null, ancestors = [];
          const reset = () => {
            current?.removeAttribute(root);
            for (const parent of ancestors) parent.removeAttribute(path);
            ancestors = [];
            current = null;
          };
          const select = () => {
            // Keep the original element and its entire subtree, including controls, notices and ads.
            const element = document.querySelector('ytmusic-player #movie_player')?.closest('ytmusic-player')
              || document.querySelector('#movie_player') || document.querySelector('ytmusic-player') || document.querySelector('video[controls]');
            if (element && current === element && ancestors[0] === element.parentElement) return;
            reset();
            if (!element) return;
            current = element;
            current.setAttribute(root, '');
            for (let p = element.parentElement; p && p !== document.body && p !== document.documentElement; p = p.parentElement) {
              p.setAttribute(path, '');
              ancestors.push(p);
            }
          };
          const set = (enabled) => {
            if (!enabled) {
              observer?.disconnect();
              observer = null;
              reset();
              document.documentElement?.removeAttribute(mode);
              style?.remove();
              style = null;
              return true;
            }
            if (!document.documentElement) return false;
            if (!style) {
              style = document.createElement('style');
              style.textContent = `
                html[${mode}], html[${mode}] body { overflow:hidden !important; margin:0 !important; background:#1f1b22 !important; }
                html[${mode}]::before { content:""; position:fixed; inset:0; z-index:2147483645; background:#1f1b22; }
                html[${mode}] [${path}] { display:contents !important; overflow:visible !important; transform:none !important; clip-path:none !important; contain:none !important; filter:none !important; }
                html[${mode}] [${root}] { display:block !important; visibility:visible !important; position:fixed !important; inset:0 !important; width:100vw !important; height:100vh !important; max-width:none !important; max-height:none !important; margin:0 !important; border-radius:0 !important; transform:none !important; z-index:2147483646 !important; background:#1f1b22 !important; }
                html[${mode}] [${root}] #movie_player { width:100% !important; height:100% !important; }
                html[${mode}] [${root}] video, html[${mode}] video[${root}] { object-fit:contain !important; }
              `;
              (document.head || document.documentElement).appendChild(style);
              document.documentElement.setAttribute(mode, '');
              observer = new MutationObserver(select);
              observer.observe(document.documentElement, { childList:true, subtree:true });
            }
            select();
            return true;
          };
          window.__candyMediaSurface = { set };
        })()
        """;
}

namespace Candy.Web;

/// <summary>Observe and control the visible media element in the first-party music player.</summary>
internal static class PlayerPage
{
    // Document-created scripts also run in subframes. Only install the bridge in the official main frame.
    public const string Install = """
        (() => {
          if (window !== window.top || location.origin !== 'https://music.youtube.com') return;
          const media = () => document.querySelector('#movie_player video, ytmusic-player video, video');
          const ad = () => !!document.querySelector('#movie_player.ad-showing, #movie_player.ad-interrupting');
          const read = () => {
            const video = media();
            const data = document.querySelector('#movie_player')?.getVideoData?.() || {};
            const bar = document.querySelector('ytmusic-player-bar');
            const urlId = new URL(location.href).searchParams.get('v') || '';
            const videoId = ad() ? urlId : (data.video_id || urlId);
            const title = bar?.querySelector('.title')?.textContent?.trim() || data.title || '';
            const artist = bar?.querySelector('.byline a, .subtitle a')?.textContent?.trim() || data.author || '';
            const errorNode = document.querySelector('yt-player-error-message-renderer #reason, .ytp-error-content-wrap .ytp-error-content');
            const error = errorNode?.textContent?.trim()?.slice(0, 300) || null;
            return {
              videoId, title: title.slice(0, 350), artist: artist.slice(0, 250),
              playing: !!video && !video.paused && !video.ended && video.readyState >= 2,
              position: !ad() && Number.isFinite(video?.currentTime) ? video.currentTime : 0,
              duration: !ad() && Number.isFinite(video?.duration) ? video.duration : 0,
              ended: !!video && video.ended && !ad(), error
            };
          };
          const control = (action, value) => {
            const video = media();
            if (!video || video.readyState < 1) return false;
            if (action === 'play') {
              video.play().catch(() => window.chrome.webview.postMessage({ type: 'gesture' }));
            }
            if (action === 'pause') video.pause();
            if (action === 'volume') { video.volume = value; video.muted = value === 0; }
            if (action === 'seek' && !ad() && Number.isFinite(video.duration))
              video.currentTime = Math.min(video.duration, Math.max(0, value));
            return true;
          };
          document.addEventListener('ended', event => {
            if (event.target === media() && !ad()) {
              const state = read();
              state.ended = true;
              window.chrome.webview.postMessage({ type: 'ended', state });
            }
          }, true);
          window.__candyPlayer = { read, control };
        })()
        """;
}

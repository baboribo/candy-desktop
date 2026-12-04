namespace Candy.Web;

/// <summary>Observe and control the visible first-party music player and its media element.</summary>
internal static class PlayerPage
{
    public const string Install = """
        (() => {
          if (window !== window.top || location.origin !== 'https://music.youtube.com' || window.__candyPlayer) return;
          const surface = () => document.querySelector('ytmusic-player #movie_player') || document.querySelector('#movie_player');
          const controller = () => {
            const element = surface();
            if (typeof element?.playVideo === 'function') return element;
            return document.querySelector('ytmusic-player')?.playerApi || null;
          };
          const media = () => surface()?.querySelector('video') || document.querySelector('ytmusic-player video') || document.querySelector('video');
          const ad = () => !!document.querySelector('#movie_player.ad-showing, #movie_player.ad-interrupting');
          const call = (player, method) => {
            try { return player?.[method]?.(); } catch { return undefined; }
          };
          const visibleError = () => {
            const node = document.querySelector('yt-player-error-message-renderer #reason, .ytp-error-content-wrap .ytp-error-content');
            if (!node || !node.getClientRects().length || node.checkVisibility?.({ visibilityProperty:true, opacityProperty:true }) === false)
              return null;
            return node.textContent.trim().slice(0, 300) || null;
          };
          const serviceError = player => {
            const visible = visibleError();
            if (visible) return visible;
            const status = call(player, 'getPlayerResponse')?.playabilityStatus;
            if (!['ERROR', 'UNPLAYABLE', 'LOGIN_REQUIRED', 'AGE_CHECK_REQUIRED'].includes(status?.status)) return null;
            if (typeof status.reason === 'string' && status.reason.trim()) return status.reason.trim().slice(0, 300);
            if (status.status === 'LOGIN_REQUIRED') return 'YouTube Music 로그인이 필요합니다.';
            if (status.status === 'AGE_CHECK_REQUIRED') return 'YouTube Music에서 연령 확인이 필요합니다.';
            return 'YouTube Music에서 이 곡을 재생할 수 없다고 응답했습니다.';
          };
          const diagnostics = () => {
            const player = controller();
            const video = media();
            const status = call(player, 'getPlayerResponse')?.playabilityStatus?.status;
            const playability = !status ? 'Unknown' : ({
              OK:'OK', LOGIN_REQUIRED:'LoginRequired', AGE_CHECK_REQUIRED:'AgeCheckRequired',
              UNPLAYABLE:'Unplayable', ERROR:'Error'
            }[status] || 'Other');
            return {
              playability, controller: typeof player?.playVideo === 'function',
              readyState: video?.readyState ?? -1,
              playerState: call(player, 'getPlayerState') ?? -2,
              mediaError: video?.error?.code || 0,
              serviceError: !!visibleError() || ['ERROR', 'UNPLAYABLE', 'LOGIN_REQUIRED', 'AGE_CHECK_REQUIRED'].includes(status)
            };
          };
          const read = () => {
            const player = controller();
            const video = media();
            const data = call(player, 'getVideoData') || {};
            const bar = document.querySelector('ytmusic-player-bar');
            const urlId = new URL(location.href).searchParams.get('v') || '';
            const inAd = ad();
            const videoId = inAd ? urlId : (data.video_id || urlId);
            const state = call(player, 'getPlayerState');
            const position = call(player, 'getCurrentTime') ?? video?.currentTime;
            const duration = call(player, 'getDuration') || video?.duration;
            const title = bar?.querySelector('.title')?.textContent?.trim() || data.title || '';
            const artist = bar?.querySelector('.byline a, .subtitle a')?.textContent?.trim() || data.author || '';
            return {
              videoId, title: title.slice(0, 350), artist: artist.slice(0, 250),
              playing: typeof state === 'number' ? state === 1 : !!video && !video.paused && !video.ended && video.readyState >= 2,
              position: !inAd && Number.isFinite(position) ? position : 0,
              duration: !inAd && Number.isFinite(duration) ? duration : 0,
              ended: !inAd && (state === 0 || !!video?.ended), error: serviceError(player)
            };
          };
          const control = (action, value) => {
            const player = controller();
            const video = media();
            try {
              if (action === 'play') {
                // A cold watch page may create/attach the video source only when its controller is asked to play.
                if (typeof player?.playVideo === 'function') player.playVideo();
                else if (video && (video.currentSrc || video.getAttribute('src') || video.querySelector('source[src]'))) {
                  video.play().catch(error => {
                    if (error.name === 'AbortError') return;
                    window.chrome.webview.postMessage({ type: error.name === 'NotAllowedError' ? 'gesture' : 'media-failure' });
                  });
                } else return false;
                return true;
              }
              if (action === 'pause') {
                if (typeof player?.pauseVideo === 'function') player.pauseVideo();
                else if (video) video.pause();
                else return false;
                return true;
              }
              if (action === 'volume') {
                if (typeof player?.setVolume === 'function') {
                  player.setVolume(Math.round(value * 100));
                  if (value > 0 && player.isMuted?.()) player.unMute?.();
                } else if (video) { video.volume = value; video.muted = value === 0; }
                else return false;
                return true;
              }
              if (action === 'seek' && !ad()) {
                const duration = call(player, 'getDuration') || video?.duration;
                if (!Number.isFinite(duration) || duration <= 0) return false;
                const target = Math.min(duration, Math.max(0, value));
                if (typeof player?.seekTo === 'function') player.seekTo(target, true);
                else if (video) video.currentTime = target;
                else return false;
                return true;
              }
            } catch { return false; }
            return false;
          };
          document.addEventListener('ended', event => {
            if (event.target === media() && !ad()) {
              const state = read();
              state.ended = true;
              window.chrome.webview.postMessage({ type: 'ended', state });
            }
          }, true);
          window.__candyPlayer = { read, control, diagnostics };
        })()
        """;
}

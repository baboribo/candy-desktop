namespace Candy.Web;

internal static class LikedSongsPage
{
    // Inspect only the requested playlist shelf. Related recommendations elsewhere on the page
    // belong to different shelves. Row data is used for cards whose play button has no link.
    public const string Read = """
        (() => {
          const url = new URL(location.href);
          if (url.origin !== 'https://music.youtube.com' ||
              !(url.pathname === '/playlist' && url.searchParams.get('list') === 'LM' || url.pathname === '/browse/VLLM')) return null;
          const root = document.querySelector('ytmusic-browse-response') || document;
          const shelf = root.querySelector('ytmusic-playlist-shelf-renderer');
          const runs = text => (text?.runs || []).map(r => r.text || '').join('') || text?.simpleText || '';
          const compact = value => (value || '').trim().replace(/\s+/g, ' ');
          const isId = id => typeof id === 'string' && /^[\w-]{11}$/.test(id);
          const validDuration = value => /^(?:\d{1,3}:)?\d{1,3}:\d{2}$/.test(value);
          const byId = new Map();
          function add(videoId, title, artist, duration) {
            if (!isId(videoId) || !compact(title) || byId.has(videoId) || byId.size >= 201) return;
            byId.set(videoId, {
              videoId, title: compact(title).slice(0, 350), artist: compact(artist).slice(0, 250),
              duration: validDuration(duration) ? duration : '', thumbnailUrl: 'https://i.ytimg.com/vi/' + videoId + '/mqdefault.jpg'
            });
          }
          function fromData(row) {
            if (!row) return;
            const cols = (row.flexColumns || []).map(c => c.musicResponsiveListItemFlexColumnRenderer?.text);
            const id = row.playlistItemData?.videoId || row.videoId ||
              row.overlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchEndpoint?.videoId ||
              row.navigationEndpoint?.watchEndpoint?.videoId || cols[0]?.runs?.[0]?.navigationEndpoint?.watchEndpoint?.videoId;
            const fixed = (row.fixedColumns || []).map(c => compact(runs(c.musicResponsiveListItemFixedColumnRenderer?.text)));
            add(id, runs(cols[0]) || runs(row.title), runs(cols[1]) || runs(row.shortBylineText), fixed.find(validDuration) || runs(row.lengthText));
          }
          const entries = shelf?.data?.contents || [];
          if (shelf) {
            for (const entry of entries) fromData(entry.musicResponsiveListItemRenderer || entry.playlistPanelVideoRenderer);
            for (const row of shelf.querySelectorAll('ytmusic-responsive-list-item-renderer, ytmusic-playlist-panel-video-renderer')) {
              fromData(row.data);
              const title = row.querySelector('.title-column a[href], .flex-column.ytmusic-responsive-list-item-renderer a[href*="watch"], a[href*="watch?v="]');
              if (!title) continue;
              const link = new URL(title.href, url.origin);
              if (link.origin !== url.origin || link.pathname !== '/watch') continue;
              const artist = row.querySelector('.secondary-flex-columns .flex-column, .secondary-flex-columns yt-formatted-string, .byline');
              const length = row.querySelector('.fixed-columns .fixed-column, .fixed-columns yt-formatted-string, .duration');
              add(link.searchParams.get('v'), title.textContent, artist?.textContent, compact(length?.textContent));
            }
          }
          const continuation = shelf?.querySelector('ytmusic-continuation-item-renderer, ytmusic-continuation-renderer, yt-next-continuation');
          const more = !!continuation || entries.some(e => e.continuationItemRenderer) || (shelf?.data?.continuations?.length || 0) > 0;
          if (more && byId.size < 201) {
            const bottom = continuation || shelf.querySelector('ytmusic-responsive-list-item-renderer:last-of-type') || shelf;
            bottom.scrollIntoView({block:'end',behavior:'instant'});
          }
          const tracks = Array.from(byId.values());
          // Absence of cards while the site loads or denies access does not establish an empty library.
          const emptyMessage = Array.from(root.querySelectorAll('ytmusic-message-renderer, ytmusic-background-promo-renderer, ytmusic-library-empty-state-renderer'))
            .some(n => {
              const msg = compact(n.textContent);
              return /^(no (?:liked )?songs(?: yet| in this playlist)?[.!]?|you haven[’']t liked any songs(?: yet)?[.!]?|(?:아직\s*)?(?:좋아요(?:를)? (?:표시한|누른) )?(?:곡|노래)(?:이|가)? 없(?:습니다|어요)[.!]?)$/i.test(msg);
            });
          const header = root.querySelector('ytmusic-responsive-header-renderer, ytmusic-detail-header-renderer');
          const zeroCount = header && /(?:^|[^\d,])0\s*(?:songs?\b|tracks?\b|곡)|(?:노래|트랙)\s*0곡/.test(header.textContent.toLowerCase());
          return { songs: tracks, more, empty: tracks.length === 0 && !more && (emptyMessage || !!zeroCount) };
        })()
        """;
}

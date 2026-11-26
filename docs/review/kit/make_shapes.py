# Builds the invented test libraries (large, empty, mixed, net) under one folder. Every name is made up.
# Usage: python make_shapes.py D:\ScreenboxReviewMedia   (needs ffmpeg and ffprobe on PATH)
import os, random, shutil, subprocess, sys
random.seed(7)
root = sys.argv[1] if len(sys.argv) > 1 else r'D:\ScreenboxReviewMedia'
work = os.path.join(root, '_work')
os.makedirs(work, exist_ok=True)

def ff(*args):
    r = subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', *args], capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit('ffmpeg failed: ' + ' '.join(args) + '\n' + r.stderr)

# Small real media to copy: a 3 s video in mkv and mp4, and a 2 s song.
base_mkv = os.path.join(work, 'base.mkv'); base_mp4 = os.path.join(work, 'base.mp4'); base_mp3 = os.path.join(work, 'base.mp3')
if not os.path.exists(base_mkv):
    ff('-f', 'lavfi', '-i', 'testsrc=size=640x360:rate=24:duration=3', '-f', 'lavfi', '-i', 'sine=frequency=330:duration=3',
       '-c:v', 'libx264', '-preset', 'ultrafast', '-crf', '30', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '32k', '-shortest', base_mkv)
    ff('-i', base_mkv, '-c', 'copy', base_mp4)
    ff('-f', 'lavfi', '-i', 'sine=frequency=220:duration=2', '-c:a', 'libmp3lame', '-b:a', '48k', base_mp3)
covers = []
for i, colour in enumerate(['0x8a3b12', '0x1f4e5f', '0x5b2a6e', '0x2f5d2a', '0x6e5a1f']):
    c = os.path.join(work, f'cover{i}.jpg')
    if not os.path.exists(c):
        ff('-f', 'lavfi', '-i', f'color=c={colour}:s=600x600', '-frames:v', '1', c)
    covers.append(c)

def video(path, mp4=False):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    shutil.copyfile(base_mp4 if mp4 else base_mkv, path)

def song(path, title=None, artist=None, album=None, track=None, year=None, cover=None, genre=None):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    args = ['-i', base_mp3]
    if cover:
        args += ['-i', cover, '-map', '0:a', '-map', '1:v', '-c:v', 'mjpeg', '-disposition:v', 'attached_pic']
    else:
        args += ['-map', '0:a']
    args += ['-c:a', 'copy', '-id3v2_version', '3']
    for k, v in (('title', title), ('artist', artist), ('album', album), ('album_artist', artist), ('track', track), ('date', year), ('genre', genre)):
        if v is not None:
            args += ['-metadata', f'{k}={v}']
    ff(*args, path)

def touch(path, text=''):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'w', encoding='utf-8').write(text)

words = ['Lantern', 'Hours', 'Glass', 'Orchard', 'Northline', 'Kestrel', 'Road', 'Mirror', 'District', 'Harbour', 'Salt', 'Ember',
         'Quiet', 'Atlas', 'Paper', 'Moons', 'Copper', 'Tide', 'Velvet', 'Signal', 'Hollow', 'Crown', 'Static', 'Garden', 'Iron',
         'Lattice', 'Meadow', 'Cinder', 'Arcade', 'Pilot', 'Winter', 'Relay', 'Orbit', 'Juniper', 'Basalt', 'Folly']
def name(n=2): return ' '.join(random.sample(words, n))

counts = {'videos': 0, 'songs': 0}
def v(path, mp4=False): video(path, mp4); counts['videos'] += 1
def s(path, **k): song(path, **k); counts['songs'] += 1

# 1. Large and messy: two video locations and one music location.
L = os.path.join(root, 'large')
shows = os.path.join(L, 'Shows'); films = os.path.join(L, 'Films'); music = os.path.join(L, 'Music')
for i in range(12):                                   # tidy seasons
    show = name()
    for season in range(1, random.randint(2, 4) + 1):
        for ep in range(1, random.randint(10, 13) + 1):
            v(os.path.join(shows, show, f'Season {season}', f'{show} - S{season:02}E{ep:02} - {name(2)}.mkv'))
    if i % 3 == 0: shutil.copyfile(covers[i % 5], os.path.join(shows, show, 'poster.jpg'))
for i in range(10):                                   # release-group names, flat
    show = name(); group = random.choice(['Kumo', 'Tsuki', 'Hoshi', 'Nami'])
    for ep in range(1, random.choice([12, 13, 24, 25]) + 1):
        base = f'[{group}] {show.replace(" ", "_")} - {ep:02} [1080p][{random.randrange(16**8):08X}]'
        v(os.path.join(shows, show, base + '.mkv'))
        if ep % 2: touch(os.path.join(shows, show, base + '.ass'), '[Script Info]\n')
    os.makedirs(os.path.join(shows, show, 'Extras', 'NCOP'), exist_ok=True)
    v(os.path.join(shows, show, 'Extras', 'NCOP', 'NCOP1.mkv'))
for i in range(8):                                    # dotted scene names, a folder per season
    show = name()
    for season in (1, 2):
        for ep in range(1, 11):
            v(os.path.join(shows, f'{show} S{season:02}', f'{show.lower().replace(" ", ".")}.s{season:02}e{ep:02}.720p.web.mkv'))
for i in range(6):                                    # messy numbering and deep nesting
    show = name()
    eps = ['Ep 1', 'Episode 10', 'ep2', 'EP03 final', '4', 'Episode 5 (alt)', 'Ep.6', 'Episode 7v2']
    for e in eps: v(os.path.join(shows, 'Unsorted', 'From old drive', show, e + '.mp4'), mp4=True)
    touch(os.path.join(shows, 'Unsorted', 'From old drive', show, 'notes.nfo'), 'x')
for show in ['Café Lumière', 'Ōkami Road', 'Northline II', 'Northline 2', 'A Very Long Title About Lanterns, Harbours and the Quiet Hours Before the Signal Comes Back Again']:
    for ep in range(1, 7): v(os.path.join(shows, show, f'{show} {ep}.mkv'))
os.makedirs(os.path.join(shows, 'Empty folder'), exist_ok=True)
touch(os.path.join(shows, 'Subtitles only', 'Episode 1.srt'), '1\n00:00:00,000 --> 00:00:01,000\nHi\n')
for i in range(150):                                  # films, mostly loose
    title = name(random.choice([1, 2, 3])); year = random.randint(1968, 2025)
    if i % 4 == 0: v(os.path.join(films, f'{title} ({year})', f'{title.replace(" ", ".")}.{year}.1080p.mkv'))
    else: v(os.path.join(films, f'{title} ({year}).mkv'), mp4=(i % 5 == 0))
for i in range(30):                                   # tagged albums
    artist = name(2); album = name(2); year = random.randint(1975, 2025); cover = covers[i % 5] if i % 2 == 0 else None
    folder = os.path.join(music, artist, album)
    for t in range(1, random.randint(8, 14) + 1):
        title = name(random.choice([1, 2, 3]))
        s(os.path.join(folder, f'{t:02} - {title}.mp3'), title=title, artist=artist, album=album, track=t, year=year, cover=cover, genre=random.choice(['Ambient', 'Rock', 'Jazz', 'Electronic']))
    if i % 5 == 1: shutil.copyfile(covers[(i + 2) % 5], os.path.join(folder, 'folder.jpg'))
for i in range(40):                                   # untagged downloads: dash slugs, effects, video titles
    a = name(2).lower().replace(' ', '-'); t = name(2).lower().replace(' ', '-')
    form = i % 4
    fname = [f'{a}-{t}.mp3', f'{name(2)} - {name(2)} (Slowed + Reverb).mp3', f'{name(2)} - {name(2)} [Official Audio].mp3', f'{name(2)} (sped up).mp3'][form]
    s(os.path.join(music, 'Downloads' if i % 2 else '', fname))
for i in range(20):                                   # loose songs straight in the location
    s(os.path.join(music, f'{name(2)}.mp3'), title=None)
for i in range(3):                                    # a soundtrack with a music video in it
    folder = os.path.join(music, 'Soundtracks', f'{name(2)} OST')
    for t in range(1, 9): s(os.path.join(folder, f'{t:02} {name(2)}.mp3'), title=None, album=None)
    v(os.path.join(folder, 'Opening (music video).mp4'), mp4=True)

# 2. Empty: locations that hold nothing.
for d in ('Videos', 'Music'): os.makedirs(os.path.join(root, 'empty', d), exist_ok=True)

# 3. Mixed music and video in one location shared by both libraries.
M = os.path.join(root, 'mixed', 'Media')
for i in range(6):
    folder = os.path.join(M, 'Concerts', f'{name(2)} Live')
    v(os.path.join(folder, 'Concert film.mkv'))
    for t in range(1, 7): s(os.path.join(folder, 'Audio', f'{t:02} {name(2)}.mp3'), title=None, album=f'{name(2)} Live', artist=name(2), track=t)
for i in range(4):
    show = name()
    for ep in range(1, 9): v(os.path.join(M, 'Shows', show, f'{show} - {ep:02}.mkv'))
    for t in range(1, 5): s(os.path.join(M, 'Shows', show, 'Soundtrack', f'{t:02} {name(2)}.mp3'), title=None)
for i in range(10): s(os.path.join(M, f'{name(2)}.mp3'))
for i in range(5): v(os.path.join(M, f'{name(2)} clip.mp4'), mp4=True)

# 4. Network: a folder reached through the loopback admin share.
N = os.path.join(root, 'net', 'Share')
show = name()
for ep in range(1, 7): v(os.path.join(N, show, f'{show} - {ep:02}.mkv'))
for t in range(1, 7): s(os.path.join(N, 'Album', f'{t:02} {name(2)}.mp3'), title=name(2), artist='Kestrel Road', album='Relay', track=t)

print(counts)

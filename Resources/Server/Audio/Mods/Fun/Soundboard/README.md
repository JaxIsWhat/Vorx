Any and all take down requests scheduled for copyright, etc, an issue should be made.

I do not declare myself as the full owner of any of the sounds used in this soundboard mod. All sounds are used under fair use for parody, entertainment, and non-commercial purposes only.

## Online playlists

The soundboard can stream sounds directly from the internet instead of downloading them. Use **Add Online Sound** for a single direct audio URL, or **Import Online Playlist** for a JSON playlist.

Playlists may be a root array or an object with a `sounds`, `tracks`, `items`, `results`, or `data` array. Each entry needs a display name and an audio URL:

```json
[
  { "name": "Example", "url": "https://example.com/example.mp3" },
  { "title": "Relative Example", "file": "songs/example.ogg" }
]
```

Accepted URL keys are `url`, `mp3`, `audio`, `src`, `file`, and `path`. Accepted name keys are `name`, `title`, and `label`. Relative URLs resolve against the playlist URL.

The built-in **Stream Vorx Sound Library** option imports `SoundLibrary.json`; its `file` paths resolve against the `Sounds/` folder.

## Jamendo music search

Open **Get More Sounds → Jamendo Music** to search Jamendo and stream full tracks without downloading them. Jamendo requires a free API client ID: create an app at [devportal.jamendo.com](https://devportal.jamendo.com), paste the client ID when prompted, and it will be saved on your device. You can change it later with **Set Jamendo Client ID**.

Leave the search empty to browse popular tracks, or enter a song, artist, or genre. Clicking a result adds it to the soundboard and plays it; **Add All Jamendo Results** adds the whole page. Jamendo streams are cached in memory only.


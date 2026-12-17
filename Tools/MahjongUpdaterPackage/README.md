# Mahjong Updater

Editor-only UPM package for Mahjong: Garten der Steine. Add it once inside Unity through Window, Package Manager, the plus button, Add package from git URL, with this address:

https://github.com/Art010102/mahjong-unity-android.git?path=/Tools/MahjongUpdaterPackage

On load it waits for package resolution and compilation to finish, fetches origin/main once per editor session, and hard-resets tracked project files to origin/main when the local copy is behind. PlayerPrefs saves live outside the project and are not touched. The main project already lists this package as a dependency, so a fresh copy receives the updater automatically.

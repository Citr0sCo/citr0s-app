<p align="center">
  <img src="src/assets/apps/default.png" width="100" alt="Logo" >
</p>

<h1 align="center">Citr0s App</h1>

<p align="center">
<a href="https://github.com/Citr0sCo/citr0s-app/actions/workflows/build.yml"><img src="https://github.com/Citr0sCo/citr0s-app/actions/workflows/build.yml/badge.svg" alt="Build"></a>
<a href="https://github.com/Citr0sCo/citr0s-app/actions/workflows/deploy.yml"><img src="https://github.com/Citr0sCo/citr0s-app/actions/workflows/deploy.yml/badge.svg" alt="Publish Docker image"></a>
<a href="https://hub.docker.com/r/citr0s/citr0s-app"><img src="https://img.shields.io/docker/image-size/citr0s/citr0s-app" alt="Docker Image Size"></a>
<a href="https://hub.docker.com/r/citr0s/citr0s-app"><img src="https://img.shields.io/docker/pulls/citr0s/citr0s-app" alt="Docker pulls"></a>
<a href="https://hub.docker.com/r/citr0s/citr0s-app"><img src="https://img.shields.io/docker/v/citr0s/citr0s-app?sort=semver" alt="Docker version"></a>
</p>

<p align="center">
  <a href="https://codecov.io/gh/Citr0sCo/citr0s-app"><img src="https://codecov.io/gh/Citr0sCo/citr0s-app/branch/main/graph/badge.svg" alt="Code Coverage"></a>
</p>

---

<h4 align="center">Citr0s web profile.</h4>

---

## 🛠️ Installation

> [!NOTE]
> To run this application, you'll need [Docker](https://docs.docker.com/engine/install/) with [docker-compose](https://docs.docker.com/compose/install/).

Start off by showing some ❤️ and give this repo a star. Then from your command line:

```bash
# Create a new directory
> mkdir home-app
> cd home-app

# Create docker-compose.yml and copy the example contents into it
> touch docker-compose.yml
> nano docker-compose.yml
```

### docker-compose.yml

```yml
services:
  citr0s-app:
    image: citr0s/citr0s-app
    ports:
      - '83:80'
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ASPNETCORE_URLS=http://+:80
      # Your own Steam account: an API key and your 17-digit SteamID64
      - ASPNETCORE_STEAM_API_KEY=<YOUR_STEAM_API_KEY>
      - ASPNETCORE_STEAM_ID=<YOUR_STEAM_ID_64>
    volumes:
      - ./assets:/web-api/app/assets

```

[`examples/docker-compose.yml`](examples/docker-compose.yml) lists every setting, including Xbox, PlayStation, Nintendo and Uptime Kuma.

### Nintendo Switch

Nintendo has no public API, so the dashboard reads the (unofficial) API behind the Nintendo Switch Parental Controls app:

1. Link your Switch to the **Nintendo Switch Parental Controls** app. You can leave every restriction off.
2. Run `python tools/nintendo-session-token.py assets/nintendo-session-token.txt`, sign in through the link it prints, and paste back the **Select this account** button's link.
3. Restart the container. Set `ASPNETCORE_NINTENDO_PLAYER` to your Switch nickname if others play on the same console.

Nintendo reports minutes per game per day and nothing earlier than the link, so playtime counts from when the console was linked, there are no achievements, and "last played" is accurate to about half an hour.

Nintendo shares no artwork, genres or play times either. To fill those in from [IGDB](https://www.igdb.com/), create a free application at the [Twitch developer console](https://dev.twitch.tv/console/apps) and set `ASPNETCORE_IGDB_CLIENT_ID` and `ASPNETCORE_IGDB_CLIENT_SECRET`. Games are matched by their exact name among IGDB's Switch and Switch 2 games, a few per poll, and the Nintendo page then compares your tracked time with how long IGDB's players take to beat each game.

---

## 💡 Feature request?

For any feedback, help or feature requests, please [open a new issue](https://github.com/citr0s/citr0s-app/issues/new/choose).
Before you do, please read [the wiki](https://github.com/citr0s/citr0s-app/wiki). The question you have might be answered over there.

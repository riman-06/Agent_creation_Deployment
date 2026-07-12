# Agent_creation_Deployment

## Docker support

This project can be built and run in Docker.

### Build the image

```bash
docker build -t myagent .
```

### Run with Docker

```bash
docker run --rm -p 8080:8080 -e PORT=8080 -e GITHUB_TOKEN=your_token myagent
```

### Run with Docker Compose

```bash
docker compose up --build
```

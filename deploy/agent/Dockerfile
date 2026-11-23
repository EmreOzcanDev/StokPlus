# Self-hosted Azure Pipelines agent (Linux) that builds images through the host's Docker engine.
#   docker build -t stokplus/azp-agent deploy/agent
#   docker run -d --name stokplus-azp-agent --restart unless-stopped \
#     -e AZP_URL=https://dev.azure.com/<org> -e AZP_POOL=Default \
#     -e AZP_TOKEN_FILE=/run/secrets/azp_token -v <path-to-PAT-file>:/run/secrets/azp_token:ro \
#     -v /var/run/docker.sock:/var/run/docker.sock stokplus/azp-agent
FROM ubuntu:22.04

RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       ca-certificates curl git jq libicu70 libssl3 zlib1g tar gzip unzip \
    && rm -rf /var/lib/apt/lists/*

COPY --from=docker:cli /usr/local/bin/docker /usr/local/bin/docker
COPY --from=docker/buildx-bin /buildx /usr/libexec/docker/cli-plugins/docker-buildx

ENV TARGETARCH=linux-x64
WORKDIR /azp
COPY start.sh .
RUN chmod +x start.sh

# Root is needed to use the mounted Docker socket.
ENV AGENT_ALLOW_RUNASROOT=1
ENTRYPOINT ["./start.sh"]

# --- build ---------------------------------------------------------------
FROM node:22-alpine AS builder

WORKDIR /src

ARG VITE_API_BASE_URL=""
ENV VITE_API_BASE_URL=${VITE_API_BASE_URL}

COPY package.json package-lock.json ./
# Cached + retried: downloads survive a dropped registry connection (ECONNRESET),
# so each attempt only fetches what is still missing.
RUN --mount=type=cache,target=/root/.npm \
    for i in 1 2 3 4 5; do \
      npm ci --prefer-offline --no-audit --no-fund \
        --maxsockets=5 --fetch-retries=5 --fetch-timeout=120000 && exit 0; \
      echo "npm ci failed (attempt $i), retrying..."; \
      sleep 5; \
    done; \
    exit 1

COPY . .
RUN npm run build

# --- runtime -------------------------------------------------------------
FROM nginx:1.27-alpine

COPY nginx.conf /etc/nginx/conf.d/default.conf

RUN rm -rf /usr/share/nginx/html/*
COPY --from=builder /src/dist /usr/share/nginx/html

EXPOSE 80
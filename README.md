# SwiftMart

[Open the live demo](https://swiftmart-v2.onrender.com/) · [Check service health](https://swiftmart-v2.onrender.com/healthz)

The demo runs on Render Free with Neon PostgreSQL in Singapore. The free instance can take a few minutes to wake up. Use sample details only. Payments are disabled in this demo.

SwiftMart is a quick-commerce storefront built with ASP.NET Core MVC, five .NET 8 APIs and PostgreSQL. Browse the catalog by category, search by meaning, and sign in to manage a cart and view orders.

![SwiftMart storefront with category filters, product photos, prices and Add buttons](docs/storefront.jpg)

This guide covers [`feature/SwiftMart-Mircoservices-V2.0.1`](https://github.com/sanjeev22004/swiftMart/tree/feature/SwiftMart-Mircoservices-V2.0.1). The Node.js instructions on `main` apply to an earlier version.

## Run locally

Install Docker with Compose v2. In a Bash terminal with OpenSSL, run the following once for a new checkout.

```bash
git clone --branch feature/SwiftMart-Mircoservices-V2.0.1 --single-branch https://github.com/sanjeev22004/swiftMart.git
cd swiftMart
(umask 077 && printf 'POSTGRES_PASSWORD=%s\nJWT_SECRET=%s\n' \
  "$(openssl rand -hex 24)" "$(openssl rand -hex 32)" > .env)
docker compose up --build
```

Open [localhost:10000](http://localhost:10000) when the web service starts. The first build downloads NuGet packages and the search model. Keep the generated `.env` file private and reuse it on subsequent runs. `docker compose down` stops the app and preserves PostgreSQL data in a named volume.

### Try the demo

1. Check [the readiness endpoint](http://localhost:10000/healthz) for HTTP 200. Open the storefront and filter by category.
2. Search for `headphones`. Search ranks the entire catalog by similarity, so the best match should appear first.
3. Register a customer, sign in and add two samosas and a paneer butter masala. **My cart** should show $43.99. Remove the paneer dish and verify the new total is $30.00.
4. Select **Proceed to Checkout → Place demo order**. Check the receipt, the empty cart and the saved order under **Orders**. No payment or delivery takes place.

Run `python3 tests/smoke.py` against the default local Compose instance to check this flow, including sign-out and sign-in. Each run adds a synthetic customer and a demo order. Leave `STRIPE_TEST_KEY` unset. To exercise Stripe separately, use a test key in the local `.env` and recreate the web container with `docker compose up -d`.

A new database starts with 11 products. The catalog migration adds six dishes and drinks to the original five products. Search refreshes missing or changed entries when the container starts.

## Deploy on Render

Use **one Docker web service** and one PostgreSQL database. The storefront listens on `0.0.0.0:$PORT` (default `10000`). All five APIs listen on loopback inside the same container. Only the storefront needs a public URL.

### Render web service with Neon Free

1. Create a dedicated [Neon Free](https://neon.com/pricing) project near your Render service. In Neon, open **Connect**, turn **Connection pooling** off and copy the direct PostgreSQL URL.
2. In [Render](https://dashboard.render.com/), choose **New → Blueprint**. Select this branch and [render.yaml](render.yaml). Verify the proposed Docker web service is on the Free plan in Singapore.
3. Set the private variable `NEON_DATABASE_URL` to the URL alone, without a shell command or quotes. The Blueprint generates the signing key. The container checks the TLS certificate and uses Npgsql connection pooling.
4. After deploying, look for `Using Neon PostgreSQL with verified TLS.` and the startup messages for the five APIs and SwiftMart.Web. Check `/healthz` and run the demo steps above.

The Blueprint does not provision a Render database. The [one-time transfer](deploy/copy-db.sh) used for the original deployment is excluded from the app image. Normal starts only run pending migrations and refresh search data. Neon Free has usage limits. Check the project dashboard periodically and keep backups of any data you need.

### Existing Docker service or external PostgreSQL

Select the branch above, the repository root as the build context, `./Dockerfile` as the Dockerfile path and `/healthz` as the health check. Leave the Docker command empty. Use a dedicated PostgreSQL database and its direct endpoint. The role needs permission to create and alter tables in its schema. Back up existing data before deployment.

Set these variables in the service dashboard. Use this alternative only when `NEON_DATABASE_URL` is unset. For a manual Render deployment with Neon, use the direct URL and set the signing key yourself.

| Environment variable | Value |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | Npgsql key-value connection string for the shared database. Use the format below. |
| `ApiSettings__Secret` | A new random signing key. For manual setup use the output of `openssl rand -hex 32`. |
| `Stripe__SecretKey` | Optional Stripe test secret. Leave unset for demo mode. |

Example connection format for a hosted PostgreSQL database with a trusted TLS certificate

```text
Host=<host>;Port=5432;Database=<database>;Username=<role>;Password=<password>;SSL Mode=VerifyFull
```

Keep credentials out of Git and rotate any previously committed values before reuse. The [Render free tier](https://render.com/docs/free) sleeps after inactivity. Uploaded files and local sign-in keys are ephemeral on a free web service. Use durable object storage and persistent data-protection keys before relying on uploads or sessions across deployments.

## How the container starts

[deploy/start.sh](deploy/start.sh) starts each API after the previous one has bound its port. This serializes EF Core migrations on the shared database. The storefront calls the services directly, so the separate Ocelot gateway is optional.

| Service | Internal port | Responsibility |
| --- | --- | --- |
| Product | 7000 | Catalog and product images. A new demo database uses the bundled food photos. |
| Auth | 7002 | ASP.NET Core Identity, customer registration and JWT issuance |
| Shopping Cart | 7003 | Cart contents and totals |
| Order | 7004 | Orders and Stripe checkout |
| Search | 7005 HTTP, 5005 gRPC | Initial indexing from Products, local ONNX embeddings and similarity ranking |

If the container exits before the storefront starts, check the first API error in the deploy log. Verify the connection string, TLS hostname and schema permissions. Search also needs its model and vocabulary, which the .NET build downloads from Hugging Face. Keep one replica for this demo so migrations run in sequence.

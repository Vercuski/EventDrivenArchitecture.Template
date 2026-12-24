# Build and deployment

`.github/workflows/pipeline.yml` builds, tests, packages and deploys this service with the reusable workflows of the
[Software Factory](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/delivery-pipeline.md), pinned to a
release of it (see the comment at the top of the file).

| When | What runs |
| --- | --- |
| Pull request | Build with warnings as errors, architecture tests, all tests with a coverage report, NuGet vulnerability audit, CodeQL (unless the service was created with `--codeql false`), and an image built from the service and scanned with Trivy. Nothing is pushed or deployed. |
| Push to `main` | The same, then the image is pushed to GitHub Container Registry (`ghcr.io/<owner>/<repository>`, tagged `sha-<commit>` and `main`) with provenance and SBOM attestations (left out, with a notice, in a private repository owned by a user account, where GitHub cannot store them), and deployed to **staging**. |
| Tag `v1.2.3` | The same (the image is also tagged `1.2.3`), deployed to staging and then, once a reviewer approves, to **production**. |

The image is built by `dotnet publish -t:PublishContainer`; the Dockerfile is for local builds only. It is built on
Microsoft's chiseled image (`mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra`, set by `container-family`
in the pipeline): only what .NET needs, with ICU and time zone data, and no shell, package manager or system tools.
That leaves the vulnerability scan much less to flag, and the image is about 140 MB smaller. Without a shell,
`docker exec ... sh` does not work: read `docker logs`, or remove `container-family` from the pipeline to build on
the full `aspnet:11.0` image again. The deployment's health check runs on the host, so it needs nothing inside the
container.

## Before the first deployment

1. **A Docker host per environment**: Linux with Docker Engine, the Compose plugin and `curl`, and a `deploy` user
   in the `docker` group that you can reach with an SSH key. The factory's
   [host setup](https://github.com/Vercuski/SoftwareFactory/blob/main/docs/delivery-pipeline.md#setting-up-a-host)
   has the commands.
2. **Environments** (*Settings → Environments*): `staging` and `production`, with these secrets in each:

   | Secret | Value |
   | --- | --- |
   | `DEPLOY_HOST` | The host's name or address |
   | `DEPLOY_USER` | `deploy` |
   | `DEPLOY_SSH_KEY` | The deploy user's private key |
   | `DEPLOY_KNOWN_HOSTS` | `ssh-keyscan -t ed25519 <host>` |
   | `DEPLOY_ENV_FILE` | One `KEY=VALUE` per line. `DB_PASSWORD=<a strong password>` is required |
#if (HasAzureServiceBus)
   | | `QUEUE_CONNECTION=<the connection string of the Azure Service Bus namespace>` is required too |
#endif

   On `production`, add **required reviewers** and limit deployments to `v*` tags.
3. **CodeQL** needs GitHub Advanced Security on a private repository. Without it, set `codeql: false` on the `ci`
   job; a service created with `--codeql false` already has it. Remove that line to turn CodeQL back on.

## What is deployed

#if (HasAzureServiceBus)
`deploy/docker-compose.yml` runs the service (on port 8080 of the host) and its database, with the data in a Docker
volume. The queue is your own Azure Service Bus namespace (Standard tier or higher). Give each environment its own
namespace. The service creates its topics and subscriptions when it starts, which needs a connection string with *Manage*
rights; set `Messaging__AutoProvision` to `false` in the compose file if you create them yourself.
#else
`deploy/docker-compose.yml` runs the service (on port 8080 of the host), its database and RabbitMQ, with their data in
Docker volumes. The queue can't be reached from outside the host. To let other services use it, run RabbitMQ on its own and
point `ConnectionStrings__Queue` at it.
#endif

`DEPLOY_ENV_FILE` can also set `DB_NAME` (default `app`) and `API_PORT` (change `health-url` in the pipeline with it).
#if (!HasAzureServiceBus)
`QUEUE_PASSWORD` gives RabbitMQ its own password; without it, it uses `DB_PASSWORD`.
#endif
The passwords become part of connection strings, so use only letters and digits in them. They are set when the
volumes are first created: changing one in `DEPLOY_ENV_FILE` later does not change it in the database or queue, so change
it there first.

The deployment waits for `/health`, which includes the database. If it does not answer within the `health-timeout`, the
previous deployment is started again and the job fails. A queue that can't be reached makes `/health` report `Degraded`,
which does not fail the deployment, because the service keeps the events until the queue is back.

The deployment does not create or migrate the service's own tables: apply your migrations before deploying a version that
needs them. The outbox tables are created when the service starts.

To use a database you already run, remove the `db` services and their `depends_on` from the compose file, replace the
connection string with `${DATABASE_CONNECTION:?}`, and set that in `DEPLOY_ENV_FILE`.

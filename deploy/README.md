# Formation Football deployment

This deployment targets a dedicated Ubuntu x86_64 server with Docker Engine, Docker Compose 2.30 or later, SSH, curl, gzip and flock. PostgreSQL is provisioned separately and must be reachable from containers and the host. The web port is bound to server loopback at 8080. Use an SSH tunnel for the initial private deployment.

## Deployment flow

A push to main builds the API, Angular web and EF Core migration images in GitHub Actions. The workflow transfers the images over SSH and calls the server rollout script. The script compares the migration tree with the last recorded schema, backs up PostgreSQL before a schema change, applies the migration bundle, and starts the application containers. It checks the web page and a database-backed API endpoint. If readiness fails, it attempts to restore the previous application images.

Database migrations are never automatically reversed. Keep migrations backward compatible with the previous release, especially when removing columns. A backup listing is checked before migration, and a separate restore drill is still needed.

## Prepare the server

Install Docker using the [Docker Ubuntu instructions](https://docs.docker.com/engine/install/ubuntu/) and install the Compose plugin. Confirm that `docker compose version` reports 2.30 or later. The scripts require Linux x86_64 images and a PostgreSQL server no newer than 18. The backup client uses PostgreSQL 18.

Create a dedicated deployment account and directories on the server.

~~~bash
sudo adduser --disabled-password --gecos "" formation-deploy
sudo usermod -aG docker formation-deploy
sudo install -d -o formation-deploy -g formation-deploy -m 0750 /opt/formation-football
sudo install -d -o formation-deploy -g formation-deploy -m 0750 /opt/formation-football/releases
sudo install -d -o formation-deploy -g formation-deploy -m 0700 /opt/formation-football/shared
~~~

Docker group membership grants root-equivalent control of the host. Use a dedicated server and restrict SSH access to approved networks or a private access path. The hosted GitHub runner must be able to reach SSH. If your server is reachable only through Google IAP or a VPN, adapt the connection step before enabling this workflow.

Create a dedicated SSH key on your computer.

~~~powershell
ssh-keygen -t ed25519 -f "$HOME\.ssh\formation_football_cd" -C "formation-football-cd"
~~~

Use a dedicated key for automation. The workflow runs without an interactive passphrase prompt. Add the contents of the public key ending in `.pub` to `/home/formation-deploy/.ssh/authorized_keys` on the server. The directory should be owned by formation-deploy with mode 0700 and the file with mode 0600. Keep the private key in the GitHub environment secret described below.

Obtain the server's Ed25519 host key fingerprint through a trusted server console.

~~~bash
sudo ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub
~~~

On your computer, collect the host key and compare its fingerprint with the console result before using it. Replace HOST with the SSH hostname or IP. Add `-p PORT` if SSH uses a different port.

~~~powershell
ssh-keyscan -t ed25519 HOST
ssh-keyscan -t ed25519 HOST | ssh-keygen -lf -
~~~

Save the matching known_hosts line as the GitHub secret. For a nondefault port, the host field must be `[HOST]:PORT`. The workflow accepts DNS names and IPv4 addresses.

## Prepare PostgreSQL

Provision a dedicated database and confirm its backup and retention plan. Use an application role with read access, a migration role with schema modification rights, and a backup role able to read the full database. Ensure future tables grant the application and backup roles the required read permissions. The three configuration files must point to the same database. Use the direct database endpoint for backups and migrations when the provider offers a pooler.

On the server, create the following files as formation-deploy with mode 0600. Replace the placeholders with your actual connection details. Keep these files outside Git.

`/opt/formation-football/shared/api.env`

~~~text
ConnectionStrings__Football=Host=DB_HOST;Port=5432;Database=DB_NAME;Username=APP_USER;Password=APP_PASSWORD;SSL Mode=Require
~~~

`/opt/formation-football/shared/migrate.env`

~~~text
ConnectionStrings__Football=Host=DB_HOST;Port=5432;Database=DB_NAME;Username=MIGRATION_USER;Password=MIGRATION_PASSWORD;SSL Mode=Require
~~~

`/opt/formation-football/shared/backup.env`

~~~text
PGHOST=DB_HOST
PGPORT=5432
PGDATABASE=DB_NAME
PGUSER=BACKUP_USER
PGPASSWORD=BACKUP_PASSWORD
PGSSLMODE=require
~~~

Compose uses raw env files so dollar signs are preserved. Do not put shell quotes around whole values. Escape special characters inside the Npgsql connection string according to Npgsql connection-string syntax. Configure certificate verification according to your database provider's instructions. The host must have network access to the backup endpoint.

Example editor commands

~~~bash
sudo -u formation-deploy nano /opt/formation-football/shared/api.env
sudo -u formation-deploy nano /opt/formation-football/shared/migrate.env
sudo -u formation-deploy nano /opt/formation-football/shared/backup.env
sudo chmod 600 /opt/formation-football/shared/*.env
~~~

## Configure GitHub

In the repository, open Settings, Environments, and create `production`. Restrict deployments to the main branch. Add these environment secrets

| Secret | Value |
|---|---|
| `DEPLOY_HOST` | Server DNS name or IPv4 address |
| `DEPLOY_USER` | `formation-deploy` |
| `DEPLOY_SSH_KEY` | Complete dedicated SSH private key |
| `DEPLOY_KNOWN_HOSTS` | Verified known_hosts line for the server |

Optionally add the environment variable `DEPLOY_PORT` for a port other than 22. Avoid enabling required reviewers if every push should deploy without manual approval.

Merge the workflow and deployment files to main after preparing the server. The merge triggers the first deployment. View progress in the Actions tab. A manual run from main is also available.

## Open the private application

From your computer, open an SSH tunnel and leave it running.

~~~powershell
ssh -i "$HOME\.ssh\formation_football_cd" -N -L 8080:127.0.0.1:8080 formation-deploy@HOST
~~~

Visit http://localhost:8080. Add `-p PORT` if needed. The API is proxied through the web container. The raw event endpoint is blocked by Nginx. Public access would require a separately configured TLS reverse proxy, access policy, source permission and branding review. The current API has no authentication.

## Load data

Deployment applies schema migrations and starts the web and API services. It does not run the StatsBomb importer. Start with a database containing permitted data or arrange a separate controlled import using the repository's worker instructions. The project records written permission for intended use, and its scope and branding conditions must be checked before public display. Keep source data and backups private.

## Operations

From the server, inspect the current release and its containers.

~~~bash
cat /opt/formation-football/shared/current-release
sha=$(cat /opt/formation-football/shared/current-release)
RELEASE_SHA="$sha" docker compose -p formation-football \
  -f "/opt/formation-football/releases/$sha/compose.production.yml" ps
RELEASE_SHA="$sha" docker compose -p formation-football \
  -f "/opt/formation-football/releases/$sha/compose.production.yml" logs --tail=100 api web
~~~

Backups are stored in `/opt/formation-football/shared/backups` before schema changes. Set a retention and off-server backup policy based on database size and recovery needs. Images and release directories are retained for application rollback. Manage their disk usage deliberately.

To roll back an application release manually, confirm the old image and release directory exist and the old application supports the current schema. Set `RELEASE_SHA` to that release and run Compose with its release file. Update the current-release marker only after checking readiness. Database restore requires a separate recovery decision and a verified backup.

After a database restore or replacement, reconcile `current-schema` with the actual database migration history before deploying again. The marker only tracks migrations applied through this deployment script.

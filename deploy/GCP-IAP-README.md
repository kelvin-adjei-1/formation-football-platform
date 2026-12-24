# Formation Football deployment through Google Cloud IAP

This guide supersedes the direct-SSH instructions in deploy/README.md for the GCP deployment. The workflow builds the existing images, connects through IAP using a short-lived OS Login key, and invokes the existing deploy/deploy.sh as formation-deploy. It pins the VM's SSH host key. Database credentials remain on the VM in the three protected env files.

## Requirements

- A dedicated Ubuntu x86_64 Compute Engine VM with OS Login enabled, IAP SSH access from 35.235.240.0/20 to TCP 22, and outbound access to Neon and container registries.
- The VM must have no attached service account for the included IAM setup. The setup script stops if one is attached. A VM with an attached service account needs a separate review of the service-account-user grant.
- Docker Engine and Compose 2.30 or later, curl, flock, tar and gzip on the VM.
- A GitHub repository with Actions enabled and a production environment.
- A Google Cloud administrator able to enable APIs, create the federation pool/provider and service account, and change IAM on the project and VM.

## 1. Prepare the VM

Connect from Windows PowerShell, replacing the project ID.

~~~powershell
$projectId = "YOUR_PROJECT_ID"
$zone = "us-central1-a"
$vm = "formation-football-dev"
gcloud compute ssh $vm --project=$projectId --zone=$zone --tunnel-through-iap
~~~

Run the following inside the Ubuntu SSH session. They create the deployment account if missing and configure its directories. Docker group membership is root-equivalent.

~~~bash
if ! id formation-deploy >/dev/null 2>&1; then
  sudo adduser --disabled-password --gecos "" formation-deploy
fi
sudo usermod -aG docker formation-deploy
sudo install -d -o formation-deploy -g formation-deploy -m 0750 /opt/formation-football
sudo install -d -o formation-deploy -g formation-deploy -m 0750 /opt/formation-football/releases
sudo install -d -o formation-deploy -g formation-deploy -m 0700 /opt/formation-football/shared
sudo docker compose version
sudo -u formation-deploy docker info >/dev/null && echo "Deployment account can use Docker"
sudo stat -c '%U:%G %a %n' /opt/formation-football/shared/api.env /opt/formation-football/shared/migrate.env /opt/formation-football/shared/backup.env
~~~

The three env files must exist, be owned by formation-deploy and have mode 600. Configure their Neon roles as described in deploy/README.md. Do not paste credentials into GitHub or the terminal output. If files are missing, create them with sudo -u formation-deploy nano and set mode 600. Check the Compose version is at least 2.30.

Obtain the public host key through your authenticated IAP SSH connection. From PowerShell after exiting the VM, run

~~~powershell
gcloud compute ssh $vm --project=$projectId --zone=$zone --tunnel-through-iap --command="sudo cat /etc/ssh/ssh_host_ed25519_key.pub"
gcloud compute ssh $vm --project=$projectId --zone=$zone --tunnel-through-iap --command="sudo ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub"
~~~

Save the first two fields of the public key line for GCP_VM_HOST_KEY, for example ssh-ed25519 followed by the base64 key. The trailing comment is excluded. Keep the fingerprint for future verification. Never copy the private host key.

## 2. Configure Google Cloud federation

Find the numeric GitHub repository ID. With GitHub CLI signed in to the correct account, run

~~~bash
gh api repos/OWNER/REPOSITORY --jq .id
~~~

This is the numeric ID, not the repository name or a token. For a private repository, use an account with access.

Open Google Cloud Shell. Upload the downloaded formation-football-iap-cd.zip using the Cloud Shell upload menu. Unzip it and run the setup script with your actual values.

~~~bash
unzip formation-football-iap-cd.zip
PROJECT_ID="YOUR_PROJECT_ID"
ZONE="us-central1-a"
VM="formation-football-dev"
REPO_ID="YOUR_NUMERIC_GITHUB_REPOSITORY_ID"
bash formation-football-iap-cd/payload/deploy/setup-gcp-iap.sh "$PROJECT_ID" "$ZONE" "$VM" "$REPO_ID"
~~~

The script asks for the project ID before creating resources. It creates a dedicated service account and a GitHub OIDC provider. The provider accepts the specified repository's main branch in the production environment for push or manual runs. It grants Compute Viewer at project scope, IAP access restricted to the VM's current internal IP and port 22, and OS Admin Login on the VM. OS Admin Login grants sudo on that VM. Review these permissions before running. The project-wide viewer role can read other Compute resources, so a dedicated GCP project is preferable.

The script prints the GitHub variable values. It refuses to overwrite existing named resources. If it fails after creating some resources, inspect the service account, pool and IAM bindings in Google Cloud before completing or removing anything. Do not rerun blindly. IAM propagation can take several minutes. If the VM internal IP changes, review and update the IAP binding.

## 3. Configure GitHub

In the repository, open Settings → Environments and create production. Restrict deployment branches to main. Add these environment variables under the production environment.

| Variable | Value |
|---|---|
| GCP_PROJECT_ID | Google Cloud project ID |
| GCP_ZONE | us-central1-a or your VM zone |
| GCP_VM_NAME | formation-football-dev or your VM name |
| GCP_WORKLOAD_IDENTITY_PROVIDER | Provider resource name printed by the setup script |
| GCP_DEPLOY_SERVICE_ACCOUNT | Service account email printed by the setup script |
| GCP_VM_HOST_KEY | ssh-ed25519 and the base64 public key from step 1 |
| GCP_DEPLOY_ENABLED | false initially |

These values are identifiers or public key material. The workflow obtains short-lived Google credentials with OIDC and creates a temporary SSH key on the runner. The old DEPLOY_SSH_KEY, DEPLOY_KNOWN_HOSTS, DEPLOY_HOST and DEPLOY_USER secrets are unused. Your Neon passwords stay in the VM env files.

## 4. Install and run

Install the package into the local repository with the included PowerShell installer. Review the diff, commit on a branch, and merge to main. With GCP_DEPLOY_ENABLED=false the first push skips deployment.

In GitHub Actions, select Deploy Formation Football → Run workflow on main. Leave check_only enabled. The check verifies the pinned SSH host key, IAP access, sudo to formation-deploy, basic server tools, Docker, the env files and a read-only database connection using backup.env. It can pull postgres:18-alpine. It does not run migrations or test the API and migration passwords.

After the check passes, set GCP_DEPLOY_ENABLED=true. Run the workflow manually with check_only disabled for the first deployment, or push a new commit to main. Future pushes to main deploy automatically.

The rollout script backs up the database when the migration tree changes, applies migrations, starts the containers and checks readiness. It can roll application images back after a failed readiness check. It never automatically reverses database migrations. Test restores separately and manage backup and image retention.

## 5. Open the application

After a successful deployment, run in Windows PowerShell and leave the session open.

~~~powershell
gcloud compute ssh $vm --project=$projectId --zone=$zone --tunnel-through-iap -- -N -L 8080:127.0.0.1:8080
~~~

Open http://localhost:8080. The application is private to this tunnel. Public portfolio access needs a separate HTTPS and access-control design plus data-rights review.

## Troubleshooting

- OIDC permission denied: check the numeric repository ID, main branch, production environment, default GitHub OIDC subject format and the provider condition.
- IAP 403 or timeout: check the IAP binding's destination IP and port, firewall source range, VM status, and IAM propagation.
- SSH host key verification failed: check GCP_VM_HOST_KEY against the trusted VM public key. Update only after verifying an intentional VM rebuild or host-key change.
- OS Login or sudo denied: check the VM's OS Login configuration and instance-level OS Admin Login grant. The included setup assumes no attached VM service account.
- Docker permission denied: check the formation-deploy account's docker group and Docker service status.
- Database authentication failed: verify backup.env and the Neon role and branch. The API and migration credentials are exercised during deployment.

## References

- https://docs.github.com/en/actions/how-tos/secure-your-work/security-harden-deployments/oidc-in-google-cloud-platform
- https://docs.cloud.google.com/iap/docs/using-tcp-forwarding
- https://docs.cloud.google.com/compute/docs/oslogin/set-up-oslogin

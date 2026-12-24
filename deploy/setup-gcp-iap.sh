#!/usr/bin/env bash
set -Eeuo pipefail

if [[ $# != 4 ]]; then
  echo "Usage: bash setup-gcp-iap.sh PROJECT_ID ZONE VM_NAME GITHUB_REPOSITORY_ID" >&2
  exit 2
fi
project=$1 zone=$2 vm=$3 repo_id=$4
[[ "$project" =~ ^[a-z][a-z0-9-]{4,28}[a-z0-9]$ ]] || { echo "Invalid project ID" >&2; exit 2; }
[[ "$zone" =~ ^[a-z0-9-]+$ && "$vm" =~ ^[a-z]([-a-z0-9]*[a-z0-9])?$ ]] || { echo "Invalid zone or VM name" >&2; exit 2; }
[[ "$repo_id" =~ ^[0-9]{1,15}$ ]] || { echo "Use the numeric GitHub repository ID" >&2; exit 2; }
command -v gcloud >/dev/null
command -v python3 >/dev/null
sa="football-cd-$repo_id"
pool="football-cd-$repo_id"
email="$sa@$project.iam.gserviceaccount.com"

echo "Preparing IAM for $project / $zone / $vm and GitHub repository ID $repo_id."
echo "This creates a service account and federation provider and adds IAM bindings."
echo "The service account receives administrator SSH access to this VM."
read -r -p "Type the project ID to continue: " answer
[[ "$answer" == "$project" ]] || { echo "Cancelled."; exit 1; }

gcloud services enable compute.googleapis.com iap.googleapis.com oslogin.googleapis.com \
  iam.googleapis.com iamcredentials.googleapis.com sts.googleapis.com \
  --project="$project" --quiet
ip=$(gcloud compute instances describe "$vm" --project="$project" --zone="$zone" \
  --format='value(networkInterfaces[0].networkIP)')
python3 - "$ip" <<'PY'
import ipaddress, sys
ipaddress.IPv4Address(sys.argv[1])
PY
attached=$(gcloud compute instances describe "$vm" --project="$project" --zone="$zone" \
  --format='value(serviceAccounts[0].email)')
if [[ -n "$attached" ]]; then
  echo "VM has an attached service account. Review OS Login's serviceAccountUser requirement first; no IAM resources were created." >&2
  exit 1
fi
number=$(gcloud projects describe "$project" --format='value(projectNumber)')
[[ "$number" =~ ^[0-9]+$ ]] || { echo "Could not resolve project number" >&2; exit 1; }
if gcloud iam service-accounts describe "$email" --project="$project" >/dev/null 2>&1 ||
   gcloud iam workload-identity-pools describe "$pool" --location=global --project="$project" >/dev/null 2>&1; then
  echo "A named setup resource already exists. Inspect it before continuing; this script will not replace it." >&2
  exit 1
fi

gcloud iam service-accounts create "$sa" --project="$project" \
  --display-name="Formation Football GitHub CD" --quiet
gcloud iam workload-identity-pools create "$pool" --project="$project" --location=global \
  --display-name="Formation Football GitHub CD" --quiet
condition="assertion.repository_id == '$repo_id' && assertion.ref == 'refs/heads/main' && assertion.sub.endsWith(':environment:production') && (assertion.event_name == 'push' || assertion.event_name == 'workflow_dispatch')"
gcloud iam workload-identity-pools providers create-oidc github \
  --project="$project" --location=global --workload-identity-pool="$pool" \
  --display-name="GitHub Actions" --issuer-uri="https://token.actions.githubusercontent.com" \
  --attribute-mapping="google.subject=assertion.sub,attribute.repository_id=assertion.repository_id" \
  --attribute-condition="$condition" --quiet
gcloud iam service-accounts add-iam-policy-binding "$email" --project="$project" \
  --role=roles/iam.workloadIdentityUser \
  --member="principalSet://iam.googleapis.com/projects/$number/locations/global/workloadIdentityPools/$pool/attribute.repository_id/$repo_id" --quiet
gcloud projects add-iam-policy-binding "$project" --member="serviceAccount:$email" \
  --role=roles/compute.viewer --condition=None --quiet
gcloud projects add-iam-policy-binding "$project" --member="serviceAccount:$email" \
  --role=roles/iap.tunnelResourceAccessor \
  --condition="expression=destination.ip == '$ip' && destination.port == 22,title=football_iap_ssh" --quiet
gcloud compute instances add-iam-policy-binding "$vm" --project="$project" --zone="$zone" \
  --member="serviceAccount:$email" --role=roles/compute.osAdminLogin --quiet

echo
echo "Set these GitHub production environment variables."
echo "GCP_PROJECT_ID=$project"
echo "GCP_ZONE=$zone"
echo "GCP_VM_NAME=$vm"
echo "GCP_WORKLOAD_IDENTITY_PROVIDER=projects/$number/locations/global/workloadIdentityPools/$pool/providers/github"
echo "GCP_DEPLOY_SERVICE_ACCOUNT=$email"
echo "Also set GCP_VM_HOST_KEY using the trusted IAP SSH command in GCP-IAP-README.md."
echo "IAM changes can take several minutes to propagate."

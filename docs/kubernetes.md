# Containers and Kubernetes

The live site runs on Azure App Service ([production.md](production.md)). This page covers the other way to run it:
as a container image on Kubernetes. It starts with the cluster built into Docker Desktop, on your own computer, and
the same image and files are the starting point for Azure Kubernetes Service (AKS).

| File | What it is |
|---|---|
| [`Dockerfile`](../Dockerfile) | How to build the image: the API with the React app inside |
| [`.dockerignore`](../.dockerignore) | What the build never sees (build output, secrets) |
| [`deploy/k8s/base`](../deploy/k8s/base) | The app as Kubernetes objects, the same on every cluster |
| [`deploy/k8s/local`](../deploy/k8s/local) | Additions for Docker Desktop: SQL Server, settings, secrets, a port on localhost |

## The words

| Word | Meaning |
|---|---|
| **Image** | A packaged app with everything it needs to run: here Linux, the .NET runtime, the API and the React files. Built once, run anywhere unchanged. |
| **Container** | A running image, isolated from everything else on the machine. |
| **Registry** | Where images are stored for clusters to download (Docker Hub, Azure Container Registry). Docker Desktop's cluster doesn't need one: it uses the images on your computer. |
| **Cluster, node** | A cluster is a set of machines (nodes) that Kubernetes runs containers on. Docker Desktop's has one node. |
| **Pod** | The smallest thing Kubernetes runs: one or more containers sharing an address. Pods are disposable; Kubernetes replaces them rather than repairing them. |
| **Deployment** | Keeps a number of identical pods running, and replaces them one by one when the image or settings change. |
| **StatefulSet** | Like a Deployment, for things with data (the database): each pod keeps its name and its own disk. |
| **Service** | A fixed name and address for a changing set of pods. The app reaches the database at `sql`, whichever pod that is today. |
| **ConfigMap, Secret** | Settings and secret settings, handed to containers as environment variables. |
| **PersistentVolumeClaim** | A request for a disk that outlives pods. |
| **Probe** | A check Kubernetes makes on a container: has it started, is it ready for requests, is it still alive. |
| **Namespace** | A folder for objects in a cluster. Everything here is in `greenbeltrelay`. |
| **kubectl** | The command line for any Kubernetes cluster: `kubectl get`, `apply`, `logs`, `describe`… |
| **Kustomize** | Built into kubectl (`-k`). Combines the shared `base` with one cluster's changes, without templates. |

What happens when you deploy: `kubectl apply` sends the files to the cluster, which stores them as the **desired
state**. Controllers then work to make the real state match, and keep doing so. You describe *what* should exist,
not the steps to get there. If a pod dies, the Deployment notices it has fewer pods than desired and starts one.

## Getting ready

1. **Docker Desktop**, a recent version. Under *Settings → Kubernetes*, turn on *Enable Kubernetes*. If it asks for a
   cluster type, choose **kubeadm** (one node; it uses the images you build). Wait for *Kubernetes running*.
2. Check kubectl is talking to that cluster:

   ```powershell
   kubectl config current-context   # docker-desktop
   kubectl get nodes                # one node, Ready
   ```

   If `kubectl version` shows a client much older than the server, the old one comes first in your PATH; Docker
   Desktop's own copy is in `C:\Program Files\Docker\Docker\resources\bin`.

## Building the image

From the repository folder:

```powershell
docker build -t greenbeltrelay:dev .
```

The [`Dockerfile`](../Dockerfile) has three stages. Node builds the React app, the .NET SDK publishes the API, and the
last stage copies just those results into a small runtime image. The tools and source code don't end up in the image
that runs. The first build downloads base images and packages and takes a few minutes; later builds reuse each step
whose inputs haven't changed.

`docker images greenbeltrelay` shows the result (around 250 MB, most of it the .NET runtime).

## Running it

```powershell
./deploy/k8s/local/new-secrets.ps1     # once: makes app.env and sql.env (random password; git ignores them)
kubectl apply -k deploy/k8s/local
```

Watch it start (Ctrl+C to stop watching):

```powershell
kubectl -n greenbeltrelay get pods --watch
```

`sql-0` comes first. SQL Server takes up to a minute before it's ready. The app's pod restarts once or twice
meanwhile, because it can't reach the database yet. That's normal: Kubernetes keeps retrying, waiting longer each time.
When both show `1/1 Running`, open **http://localhost:8080**.

The database starts empty. The first administrator is `admin@example.com`. With no email service here, the
"choose your password" link, and later the sign-in codes, go to the app's log:

```powershell
kubectl -n greenbeltrelay logs deployment/greenbeltrelay | Select-String -Context 0,6 "dev email"
```

Open the link (it says `http://localhost:8080/...`), choose a password, and sign in.

### If it doesn't start

| What you see | Why, and what to do |
|---|---|
| The app's pod shows `ImagePullBackOff` | The cluster can't find `greenbeltrelay:dev`. A **kind** cluster has its own image store and doesn't see images built with `docker build`; switch Docker Desktop to **kubeadm** (Settings → Kubernetes) |
| `kubectl get svc` shows `EXTERNAL-IP <pending>` and `localhost:8080` doesn't answer | Something else has port 8080. `Get-NetTCPConnection -LocalPort 8080 -State Listen` shows what. After a switch from kind, its load-balancer container (`envoyproxy/envoy`, named `kindccm-...`) can outlive the cluster and keep the port; `docker rm -f` it, then `kubectl -n greenbeltrelay delete svc greenbeltrelay` and apply again |
| The app's pod restarts a few times at first | SQL Server wasn't ready yet. It settles once `sql-0` is `1/1` |

## Things to try

| Try | Command | What to notice |
|---|---|---|
| See everything | `kubectl -n greenbeltrelay get all` | The Deployment made a ReplicaSet, which made the pod |
| Look inside an object | `kubectl -n greenbeltrelay describe pod -l app=greenbeltrelay` | Settings, probes, and the Events at the bottom (where to look when something won't start) |
| Follow the log | `kubectl -n greenbeltrelay logs -f deployment/greenbeltrelay` | The same log the API writes when you run it locally |
| Self-healing | `kubectl -n greenbeltrelay delete pod -l app=greenbeltrelay` | A new pod starts at once. Signed-in users stay signed in, because the keys are in the database |
| Data outlives pods | `kubectl -n greenbeltrelay delete pod sql-0` | `sql-0` comes back with the same disk, so nothing is lost |
| Change a setting | Edit a value in `deploy/k8s/local/kustomization.yaml`, then `kubectl apply -k deploy/k8s/local` | The ConfigMap gets a new name, so the Deployment rolls out a new pod |
| Watch a rolling update | `kubectl -n greenbeltrelay rollout restart deployment/greenbeltrelay`, then `get pods --watch` | The new pod starts, becomes ready, and only then does the old one stop |
| Undo a release | `kubectl -n greenbeltrelay rollout undo deployment/greenbeltrelay` | Back to the previous version |
| Look at the database | `kubectl -n greenbeltrelay port-forward svc/sql 14330:1433` | Connect SSMS or sqlcmd to `localhost,14330` as `sa` (password in `sql.env`) while it runs |
| Run the app at the wrong size | Set the memory limit in `base/deployment.yaml` to `64Mi` and apply | The pod is killed (`OOMKilled`) and restarted. Put it back afterwards |

There's no shell inside the app's container (the image is "chiseled"), so `kubectl exec ... sh` won't work. That's
deliberate. `kubectl debug` can attach a temporary container with tools if you ever need one.

## Releasing a new build

```powershell
docker build -t greenbeltrelay:dev .
kubectl -n greenbeltrelay rollout restart deployment/greenbeltrelay
```

The tag stays `dev`, so Kubernetes can't tell that the image changed: `rollout restart` tells it to replace the pods
anyway. A real cluster gives every build its own tag (say, the commit id) and changes the tag in the files. That way
the files say exactly which build runs, and `rollout undo` can go back to a known build.

The app migrates the database as it starts, as it does on App Service. Two copies can briefly overlap during a rolling
update; EF Core takes a lock while migrating, so they don't both apply the same migration.

## Starting again

| To | Command |
|---|---|
| Stop the site but keep the data | `kubectl -n greenbeltrelay scale deployment/greenbeltrelay statefulset/sql --replicas=0` (`--replicas=1` to resume) |
| Remove everything, data included | `kubectl delete namespace greenbeltrelay` |
| Also use a new password | Then delete `deploy/k8s/local/app.env` and `sql.env` and run `new-secrets.ps1` again |

Kubernetes in Docker Desktop uses memory even when idle, mostly for SQL Server's 2 GB. Turning Kubernetes off in
Docker Desktop's settings frees it all.

## Why one copy of the app

The Deployment runs one pod (`replicas: 1`). Scaling out is a one-line change, but the app isn't ready for it,
because some of its state is in memory:

- **Live updates.** Each pod only knows its own SignalR connections. A results change on pod A wouldn't reach
  browsers connected to pod B. Fix: a SignalR backplane (Azure SignalR Service or Redis).
- **Spectator counts.** Each pod counts for a minute and then saves. The save would need to add to the stored count
  rather than replace it.
- **Sign-in attempt limits.** These are counted per pod, so several pods would allow that many times the attempts.
- **Migrations.** Better run once, as a Kubernetes Job, before the new pods start.

One pod comfortably handles race-weekend traffic, so this is about learning rather than need.

## Next: Azure Kubernetes Service

The same image and `base` files would run on AKS with a `deploy/k8s/aks` folder in place of `local`. The parts that
change:

| Local | AKS |
|---|---|
| Image on your computer | Pushed to Azure Container Registry, which the cluster pulls from |
| SQL Server in a pod | Azure SQL, as App Service uses |
| `sa` password in a Secret | Workload Identity: the pod signs in to Azure SQL as a managed identity, so there's no password |
| LoadBalancer on localhost | An ingress (or Gateway API) with a TLS certificate for HTTPS, and `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so the app knows requests arrived over HTTPS |
| Emails in the log | Azure Communication Services, as App Service uses |

Cost, roughly: the free AKS tier plus one small node, a load balancer, a registry and disks come to around £50 a month,
against about £10 for App Service B1 (prices change; use the Azure pricing calculator). A learning cluster can be
deleted when you're done with it and made again from these files.

using k8s;
using k8s.Models;
using SenCloud.Api.Models;
using System.Net;
using k8s.Autorest;

namespace SenCloud.Api.Services;

public class KubernetesDeployer(IKubernetes k8s, IConfiguration config)
{
    private const string FieldManager = "sencloud";

    private string Namespace => config["Kubernetes:Namespace"] ?? "sencloud-apps";
    private string BaseDomain => config["Kubernetes:BaseDomain"] ?? "127.0.0.1.nip.io";
    private string IngressClass => config["Kubernetes:IngressClass"] ?? "traefik";

    public string HostFor(App app) => $"{app.Name}.{BaseDomain}";

    public async Task DeployAsync(App app, CancellationToken ct = default)
    {        
        var labels = new Dictionary<string, string>
        {
            ["app.kubernetes.io/name"] = app.Name,
            ["app.kubernetes.io/managed-by"] = "sencloud",
        };

        var ns = new V1Namespace
        {
            ApiVersion = "v1",
            Kind = "Namespace",
            Metadata = new V1ObjectMeta { Name = Namespace },
        };
        await k8s.CoreV1.PatchNamespaceAsync(
            new V1Patch(ns, V1Patch.PatchType.ApplyPatch), Namespace,
            fieldManager: FieldManager, force: true, cancellationToken: ct);

        // Deployment
        var deployment = new V1Deployment
        {
            ApiVersion = "apps/v1",
            Kind = "Deployment",
            Metadata = new V1ObjectMeta { Name = app.Name, Labels = labels },
            Spec = new V1DeploymentSpec
            {
                Replicas = 1,
                Selector = new V1LabelSelector { MatchLabels = labels },
                Template = new V1PodTemplateSpec
                {
                    Metadata = new V1ObjectMeta { Labels = labels },
                    Spec = new V1PodSpec
                    {
                        Containers =
                        [
                            new V1Container
                            {
                                Name = "app",
                                Image = app.Image,
                                Ports = [new V1ContainerPort { ContainerPort = app.Port }],
                            },
                        ],
                    },
                },
            },
        };
        await k8s.AppsV1.PatchNamespacedDeploymentAsync(
            new V1Patch(deployment, V1Patch.PatchType.ApplyPatch), app.Name, Namespace,
            fieldManager: FieldManager, force: true, cancellationToken: ct);

        // Service
        var service = new V1Service
        {
            ApiVersion = "v1",
            Kind = "Service",
            Metadata = new V1ObjectMeta { Name = app.Name, Labels = labels },
            Spec = new V1ServiceSpec
            {
                Selector = labels,
                Ports = [new V1ServicePort { Port = 80, TargetPort = app.Port }],
            },
        };
        await k8s.CoreV1.PatchNamespacedServiceAsync(
            new V1Patch(service, V1Patch.PatchType.ApplyPatch), app.Name, Namespace,
            fieldManager: FieldManager, force: true, cancellationToken: ct);

        // Ingress: route url to the Service, through Traefik
        var ingress = new V1Ingress
        {
            ApiVersion = "networking.k8s.io/v1",
            Kind = "Ingress",
            Metadata = new V1ObjectMeta { Name = app.Name, Labels = labels },
            Spec = new V1IngressSpec
            {
                IngressClassName = IngressClass,
                Rules =
                [
                    new V1IngressRule
                    {
                        Host = HostFor(app),
                        Http = new V1HTTPIngressRuleValue
                        {
                            Paths =
                            [
                                new V1HTTPIngressPath
                                {
                                    Path = "/",
                                    PathType = "Prefix",
                                    Backend = new V1IngressBackend
                                    {
                                        Service = new V1IngressServiceBackend
                                        {
                                            Name = app.Name,
                                            Port = new V1ServiceBackendPort { Number = 80 },
                                        },
                                    },
                                },
                            ],
                        },
                    },
                ],
            },
        };
        await k8s.NetworkingV1.PatchNamespacedIngressAsync(
            new V1Patch(ingress, V1Patch.PatchType.ApplyPatch), app.Name, Namespace,
            fieldManager: FieldManager, force: true, cancellationToken: ct);
    }

    public async Task<string> GetLogsAsync(App app, int tailLines, CancellationToken ct = default)
    {
        var pods = await k8s.CoreV1.ListNamespacedPodAsync(
            Namespace, labelSelector: $"app.kubernetes.io/name={app.Name}", cancellationToken: ct);

        // During a rollout the previous pod can briefly coexist; the newest one runs the current version
        var pod = pods.Items.OrderByDescending(p => p.Metadata.CreationTimestamp).FirstOrDefault();
        if (pod is null)
            return "";

        try
        {
            using var stream = await k8s.CoreV1.ReadNamespacedPodLogAsync(
                pod.Metadata.Name, Namespace, tailLines: tailLines, timestamps: true, cancellationToken: ct);
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync(ct);
        }
        catch (HttpOperationException ex) when (ex.Response.StatusCode == HttpStatusCode.BadRequest)
        {
            // Kubernetes rejects log requests while the container is still starting
            return $"Pod {pod.Metadata.Name} is not ready yet.";
        }
    }

        public async Task DeleteAsync(App app, CancellationToken ct = default)
    {
        // Reverse order of creation: stop routing traffic before removing the workload
        await IgnoreNotFoundAsync(() =>
            k8s.NetworkingV1.DeleteNamespacedIngressAsync(app.Name, Namespace, cancellationToken: ct));
        await IgnoreNotFoundAsync(() =>
            k8s.CoreV1.DeleteNamespacedServiceAsync(app.Name, Namespace, cancellationToken: ct));
        await IgnoreNotFoundAsync(() =>
            k8s.AppsV1.DeleteNamespacedDeploymentAsync(app.Name, Namespace, cancellationToken: ct));
    }

    // Deletion must be repeatable, including for apps whose build never created any objects
    private static async Task IgnoreNotFoundAsync(Func<Task> delete)
    {
        try
        {
            await delete();
        }
        catch (HttpOperationException ex) when (ex.Response.StatusCode == HttpStatusCode.NotFound)
        {
        }
    }
}
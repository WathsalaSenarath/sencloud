using k8s;
using k8s.Models;
using SenCloud.Api.Models;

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
        // Labels: name tags that connect the Deployment, its pods and the Service
        var labels = new Dictionary<string, string>
        {
            ["app.kubernetes.io/name"] = app.Name,
            ["app.kubernetes.io/managed-by"] = "sencloud",
        };

        // 0. Namespace: a "folder" in the cluster that holds all SenCloud apps
        var ns = new V1Namespace
        {
            ApiVersion = "v1",
            Kind = "Namespace",
            Metadata = new V1ObjectMeta { Name = Namespace },
        };
        await k8s.CoreV1.PatchNamespaceAsync(
            new V1Patch(ns, V1Patch.PatchType.ApplyPatch), Namespace,
            fieldManager: FieldManager, force: true, cancellationToken: ct);

        // 1. Deployment: "run this image, keep 1 copy alive"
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

        // 2. Service: a stable address that sends traffic to pods with these labels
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

        // 3. Ingress: route <name>.127.0.0.1.nip.io to the Service, through Traefik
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
}
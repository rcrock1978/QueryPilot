resource "azurerm_resource_group" "platform" {
  name     = "${local.name_prefix}-platform-${local.environment}-rg"
  location = local.location

  tags = {
    workload    = "querypilot"
    environment = local.environment
    managed_by  = "terraform"
  }
}

resource "azurerm_container_registry" "main" {
  name                = replace("${local.name_prefix}${local.environment}acr", "-", "")
  resource_group_name = azurerm_resource_group.platform.name
  location            = azurerm_resource_group.platform.location
  sku                 = "Premium"
  admin_enabled       = false
  anonymous_pull_enabled = false
  zone_redundancy_enabled = true
}

resource "azurerm_kubernetes_cluster" "main" {
  name                = "${local.name_prefix}-${local.environment}-aks"
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
  dns_prefix          = "${local.name_prefix}-${local.environment}"

  default_node_pool {
    name                = "system"
    node_count          = 3
    vm_size             = "Standard_D4s_v5"
    type                = "VirtualMachineScaleSets"
    enable_auto_scaling = true
    min_count           = 3
    max_count           = 9
    zones               = ["1", "2", "3"]
  }

  identity {
    type = "SystemAssigned"
  }

  network_profile {
    network_plugin    = "azure"
    network_policy    = "cilium"
    load_balancer_sku = "standard"
  }

  azure_active_directory_role_based_access_control {
    azure_rbac_enabled = true
  }

  oms_agent {
    log_analytics_workspace_id = azurerm_log_analytics_workspace.main.id
  }

  workload_identity_enabled = true
  oidc_issuer_enabled       = true
}

resource "azurerm_key_vault" "main" {
  name                = "${local.name_prefix}-${local.environment}-kv"
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
  tenant_id           = var.tenant_id
  sku_name            = "premium"

  enable_rbac_authorization     = true
  purge_protection_enabled      = true
  soft_delete_retention_days    = 90
  public_network_access_enabled = false
}

resource "azurerm_postgresql_flexible_server" "main" {
  name                   = "${local.name_prefix}-${local.environment}-pg"
  resource_group_name    = azurerm_resource_group.platform.name
  location               = azurerm_resource_group.platform.location
  version                = "16"
  delegated_subnet_id    = azurerm_subnet.postgres.id
  private_dns_zone_id    = azurerm_private_dns_zone.postgres.id
  administrator_login    = "qpadmin"
  administrator_password = data.azurerm_key_vault_secret.pg_admin.value
  zone                   = "1,2,3"
  high_availability {
    mode                      = "ZoneRedundant"
    standby_availability_zone = "3"
  }
  storage_mb = 131072
  sku_name   = "GP_Standard_D4s_v3"
}

resource "azurerm_redis_cache" "main" {
  name                = "${local.name_prefix}-${local.environment}-redis"
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
  capacity            = 2
  family              = "P"
  sku_name            = "Premium"
  redis_version       = "7"
  zones               = ["1", "2", "3"]
}

resource "azurerm_servicebus_namespace" "main" {
  name                = "${local.name_prefix}-${local.environment}-sb"
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
  sku                 = "Premium"
  capacity            = 1
  zone_redundant      = true
}

resource "azurerm_log_analytics_workspace" "main" {
  name                = "${local.name_prefix}-${local.environment}-log"
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
  sku                 = "PerGB2018"
  retention_in_days   = 90
}

resource "azurerm_application_insights" "main" {
  name                = "${local.name_prefix}-${local.environment}-appi"
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
  workspace_id        = azurerm_log_analytics_workspace.main.id
  application_type    = "web"
}

resource "azurerm_private_dns_zone" "postgres" {
  name                = "privatelink.postgres.database.azure.com"
  resource_group_name = azurerm_resource_group.platform.name
}

resource "azurerm_virtual_network" "main" {
  name                = "${local.name_prefix}-${local.environment}-vnet"
  address_space       = ["10.40.0.0/16"]
  location            = azurerm_resource_group.platform.location
  resource_group_name = azurerm_resource_group.platform.name
}

resource "azurerm_subnet" "aks" {
  name                 = "aks"
  virtual_network_name = azurerm_virtual_network.main.name
  resource_group_name  = azurerm_resource_group.platform.name
  address_prefixes     = ["10.40.0.0/20"]
}

resource "azurerm_subnet" "postgres" {
  name                 = "postgres"
  virtual_network_name = azurerm_virtual_network.main.name
  resource_group_name  = azurerm_resource_group.platform.name
  address_prefixes     = ["10.40.16.0/24"]
  delegation {
    name = "postgres"
    service_delegation {
      name = "Microsoft.DBforPostgreSQL/flexibleServers"
    }
  }
}

data "azurerm_key_vault_secret" "pg_admin" {
  name         = "pg-admin-password"
  key_vault_id = azurerm_key_vault.main.id
}

output "aks_name" {
  value = azurerm_kubernetes_cluster.main.name
}

output "acr_login_server" {
  value = azurerm_container_registry.main.login_server
}

output "key_vault_uri" {
  value = azurerm_key_vault.main.vault_uri
}

output "servicebus_endpoint" {
  value = azurerm_servicebus_namespace.main.endpoint
}

output "app_insights_connection_string" {
  value     = azurerm_application_insights.main.connection_string
  sensitive = true
}

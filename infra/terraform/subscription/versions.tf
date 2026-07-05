terraform {
  required_version = ">= 1.9.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.0"
    }
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.0"
    }
  }

  backend "azurerm" {
    # Configure remote backend via -backend-config or env vars at init time.
  }
}

provider "azurerm" {
  features {}
  storage_use_azuread = true
}

provider "azuread" {}

locals {
  name_prefix = "qp"
  environment = terraform.workspace
  location    = var.location
}

variable "location" {
  description = "Azure region for all resources."
  type        = string
  default     = "eastus2"
}

variable "tenant_id" {
  description = "Entra ID tenant id hosting QueryPilot identities."
  type        = string
}

variable "subscription_id" {
  description = "Subscription id for the workload."
  type        = string
}

variable "owner_object_id" {
  description = "Object id of the human owner granted TenantOwner role."
  type        = string
}

variable "project_name" {
  description = "Name of the project"
  type        = string
  default     = "pulsegate"
}

variable "environment" {
  description = "Deployment environment (dev, staging, prod)"
  type        = string
  default     = "dev"
}

variable "location" {
  description = "Azure region"
  type        = string
  default     = "southeastasia"
}

variable "aks_node_count" {
  description = "Initial node count for AKS default node pool"
  type        = number
  default     = 2
}

variable "aks_vm_size" {
  description = "VM size for AKS nodes"
  type        = string
  default     = "Standard_B2s"
}

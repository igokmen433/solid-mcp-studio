"""Hybrid Python MCP layer backed by the strongly-typed C# SolidWorks bridge."""

from .bridge_client import BridgeError, SwBridgeClient, get_bridge_client

__all__ = ["BridgeError", "SwBridgeClient", "get_bridge_client"]

# Run APIM Kusto Agent with OpenAPI Tools
#
# This script invokes the agent created with OpenAPI tools.
# Since Foundry agents can't be invoked directly via OpenAI API,
# we extract the agent's config and use chat completions with tool handling.

import json
from azure.ai.projects import AIProjectClient
from azure.identity import DefaultAzureCredential, get_bearer_token_provider
from openai import AzureOpenAI

# Configuration
PROJECT_ENDPOINT = "https://apim-icm-insights-resource.services.ai.azure.com/api/projects/apim-icm-insights"
AZURE_OPENAI_ENDPOINT = "https://apim-icm-insights-resource.services.ai.azure.com"
AGENT_NAME = "apim-kusto-agent-openapi"


def run_agent(user_query: str) -> str:
    """Run the agent by extracting its config and using chat completions."""
    
    credential = DefaultAzureCredential()
    
    # Get agent details from Projects API
    projects_client = AIProjectClient(
        endpoint=PROJECT_ENDPOINT,
        credential=credential,
    )
    
    agent = projects_client.agents.get(AGENT_NAME)
    print(f"Using agent: {agent.name}")
    
    # Extract agent definition
    agent_def = agent.get("versions", {}).get("latest", {}).get("definition", {})
    model = agent_def.get("model", "gpt-4.1")
    instructions = agent_def.get("instructions", "")
    
    print(f"Model: {model}")
    
    # Create Azure OpenAI client
    token_provider = get_bearer_token_provider(credential, "https://cognitiveservices.azure.com/.default")
    openai_client = AzureOpenAI(
        azure_endpoint=AZURE_OPENAI_ENDPOINT,
        azure_ad_token_provider=token_provider,
        api_version="2024-10-21"
    )
    
    # Extract tools from agent definition and convert to OpenAI format
    tools = []
    agent_tools = agent_def.get("tools", [])
    for tool in agent_tools:
        if tool.get("type") == "openapi":
            openapi_spec = tool.get("openapi", {}).get("spec", {})
            # Convert OpenAPI paths to function tools
            for path, methods in openapi_spec.get("paths", {}).items():
                for method, details in methods.items():
                    operation_id = details.get("operationId")
                    if operation_id:
                        # Build parameters schema from OpenAPI
                        params = {"type": "object", "properties": {}, "required": []}
                        for param in details.get("parameters", []):
                            params["properties"][param["name"]] = {
                                "type": param.get("schema", {}).get("type", "string"),
                                "description": param.get("description", "")
                            }
                            if param.get("required"):
                                params["required"].append(param["name"])
                        
                        # Handle request body for POST
                        if "requestBody" in details:
                            body_schema = details["requestBody"].get("content", {}).get("application/json", {}).get("schema", {})
                            params = body_schema
                        
                        tools.append({
                            "type": "function",
                            "function": {
                                "name": operation_id,
                                "description": details.get("summary", ""),
                                "parameters": params
                            }
                        })
    
    print(f"Tools: {[t['function']['name'] for t in tools]}")
    
    # Build messages
    messages = [
        {"role": "system", "content": instructions},
        {"role": "user", "content": user_query}
    ]
    
    # Note: OpenAPI tools in Foundry are supposed to be called automatically by the service.
    # Since we can't invoke the agent directly, we'll just use chat completions.
    # The actual HTTP calls to Azure Functions won't happen unless we handle them manually.
    
    response = openai_client.chat.completions.create(
        model=model,
        messages=messages,
        tools=tools if tools else None
    )
    
    print(f"Finish reason: {response.choices[0].finish_reason}")
    
    # If the model wants to call tools, we'd need to handle that manually
    # For now, just return what we get
    if response.choices[0].finish_reason == "tool_calls":
        tool_calls = response.choices[0].message.tool_calls
        tool_names = [tc.function.name for tc in tool_calls]
        return f"Agent wants to call tools: {tool_names}\n\nNote: OpenAPI tools are designed to be called automatically by Foundry service. To test locally, use the run_agent_with_tools.py script which handles tool calls manually."
    
    return response.choices[0].message.content or ""


if __name__ == "__main__":
    queries = [
        "List the tables available in APIMProd database",
        "Show me the schema for the Orchestration table",
    ]
    
    query = queries[0]
    print(f"\n{'='*60}")
    print(f"Query: {query}")
    print('='*60 + "\n")
    
    response = run_agent(query)
    
    print(f"\n{'='*60}")
    print("Agent Response:")
    print('='*60)
    print(response)

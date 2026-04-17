# AI Prompts Log

## 2026-04-17 Prompt 001

We’re going to build a order routing service with C# ASP.NET. We won’t use a database but instead use 2 CSV files representing suppliers and products, found in the “data” folder. Our service will first need to load in and save supplier and product data to later service order requests received in a POST “/api/route” endpoint. We’ll work out the routing logic later but for now let’s create the scaffolding for this web service. We’ll use HTTP and listen to localhost port 8000. We’ll want to also maintain 2 md files: README.md and AI_PROMPTS.md, the latter containing this and future Copilot prompts for review later. Make sure to use abstraction where possible, example: separate Controllers and Services functionality in their own directories and modules. Use the header line in each CSV file for model naming, but fix any spelling errors like "suplier_name". Also use the “data/sample_orders.json” file to model the /api/route request body. We’ll handle the response payload later.

## 2026-04-17 Prompt 002

To implement the routing logic to handle /api/route, use the following rules to determine which supplier to us. I’m going to use the design text I was given but ask for clarifications if anything is unclear.

1. Implements routing logic that considers:
   a. Product capabilities: Can the supplier fulfill this product category?
   b. Geographic coverage: Does the supplier serve this ZIP code? (unless mail_order is true)
   c. Mail order eligibility: If order allows mail order, consider suppliers with can_mail_order=y
   d. Customer experience: Minimize number of shipments when possible
   e. Quality considerations: Factor in customer satisfaction scores
2. Returns a routing decision showing which items go to which suppliers.

Routing Logic Priorities:
Your router should optimize for (in order of importance):

1. Feasibility: Only route to suppliers who can actually fulfill the items
2. Customer experience: Prefer fewer shipments (consolidate with one supplier when possible)
3. Quality: When multiple options exist, prefer higher-rated suppliers
4. Geographic preference: Prefer local suppliers over mail-order when ratings are similar

Response will always return HTTP 200 unless internal error 500. The feasible field tells you whether routing succeeded.

Successful Routing Example:
{ "feasible": true, "routing": [ { "supplier_id": "SUP-005", "supplier_name": "Respiratory Care Co Co", "items": [ { "product_code": "WC-STD-001", "quantity": 1, "category": "wheelchair", "fulfillment_mode": "local" } ] } ] }

Unsuccessful Routing Example:
{ "feasible": false, "errors": [ "Order must include at least one line item.", "Order must include a valid customer_zip." ] }

See “data/sample_orders.json” for example orders to use for these tests.

## 2026-04-17 Prompt 003

Update the README with instructions for running tests

## 2026-04-17 Prompt 004

Although productCategories is formatted as a comma-separated string in the CSV file, let's store it internally as a list of productCategory types which we'll define as string. We'll use strings instead of enums since we don't know what are all possible values for productCategory at this time.

## 2026-04-17 Prompt 005

Here is another sample request payload. Notice that the "priority" field is not required, default to "standard":

{
"order_id": "ORD-EXAMPLE",
"customer_zip": "10015",
"mail_order": false,
"items": [
{ "product_code": "WC-STD-001", "quantity": 1 },
{ "product_code": "OX-PORT-024", "quantity": 1 }
]
}

## 2026-04-17 Prompt 006

From the design verify the suppliers.csv has this format. Note ServiceZips can be a list and a range.

The suppliers.csv contains realistic, somewhat messy data:
• supplier_id: Unique identifier (e.g., "SUP-001")
• supplier_name: Business name
• service_zips: ZIP codes served - can be:
o Explicit list: "10001, 10002, 10003"
o Range: "10001-10100"
• product_categories: Comma-separated list of categories they handle
• customer_satisfaction_score: Rating 1-10, or "no ratings yet"
• can_mail_order?: "y" or "n" (whether they ship nationally)
Note: When an order’s `mail_order` attribute is false, only route to suppliers serving the
customer's ZIP code. When `mail_order` is true, any supplier with can_mail_order? = "y" is
eligible regardless of ZIP code.

## 2026-04-17 Prompt 007

We want to containerize this API service so add a dockerfile.

## 2026-04-17 Prompt 008

Add Docker section to README.md as well

## 2026-04-17 Prompt 009

Walk me through the #sym:BuildRoutingDecision method and describe the processing steps so I can compare to the requirements.

## 2026-04-17 Prompt 010

Would it make more sense to use the term "Shipments" instead of "Assignments" in our naming convention in the OrderRoutingService?

## 2026-04-17 Prompt 011

Yes, please rename symbols

## 2026-04-17 Prompt 012

In #sym:BuildRoutingDecision rename internal symbols from "Assignments" to "Shipments" where appropriate for clearer domain language.

## 2026-04-17 Prompt 013

Optimize #sym:BuildRoutingDecision with an optimistic single-supplier fast-path check before running full dynamic programming--quickly check whether any single supplier can fulfill all items in one shipment.  Move this single-supplier check into a separate method to improve readability.

## 2026-04-17 Prompt 014

The design text is not clear on this but I think a supplier serviceZips value of "00100-99999" means the supplier is never local, mail-order only. Adjust logic to treat in ZipMatches() to handle this case and add test case.

## Template For Future Entries

## YYYY-MM-DD Prompt NNN

[Paste full Copilot prompt here]


$(document).ready(function () {

    // Load product details through AJAX
    function loadProductDetails(productId, updateHistory = true) {

        $.ajax({
            url: "/Product/GetDetails",
            type: "GET",
            data: { id: productId },
            dataType: "json",

            success: function (data) {

                // Populate product information
                $("#detailName").text(data.name);
                $("#detailDescription").text(data.description);

                $("#detailPrice").text(
                    "Rs. " + Number(data.price).toLocaleString("en-PK")
                );

                $("#detailCategory").text(
                    data.category?.name ?? "Uncategorized"
                );

                $("#detailProductId").val(data.id);
                $("#detailStock").text(data.stockQuantity > 0 ? `In stock (${data.stockQuantity})` : "Out of stock");
                $("#detailAddButton").prop("disabled", data.stockQuantity <= 0);

                // Populate product image
                if (data.imageUrl) {
                    $("#detailImage")
                        .attr("src", data.imageUrl)
                        .attr("alt", data.name)
                        .show();
                } else {
                    $("#detailImage")
                        .removeAttr("src")
                        .hide();
                }

                // Switch screens
                $("#productsScreen").hide();
                $("#detailsScreen").show();

                window.scrollTo(0, 0);

                // Change browser URL without reloading
                if (updateHistory) {
                    history.pushState(
                        { productId: productId },
                        "",
                        "/Product/Detail/" + productId
                    );
                }
            },

            error: function () {
                alert("Unable to load product details.");
            }
        });
    }

    // View Details button
    $(".detailbtn").click(function () {

        let productId = $(this).data("product-id");

        loadProductDetails(productId);
    });

    // Back button
    $("#backButton").click(function () {

        if (history.state && history.state.productId) {
            history.back();
        } else {
            $("#detailsScreen").hide();
            $("#productsScreen").show();

            history.replaceState(null, "", "/Product/Index");
        }
    });

    // Browser Back and Forward buttons
    window.addEventListener("popstate", function (event) {

        if (event.state && event.state.productId) {

            // Re-fetch the selected product without adding history
            loadProductDetails(event.state.productId, false);

        } else {

            $("#detailsScreen").hide();
            $("#productsScreen").show();

        }
    });

});
